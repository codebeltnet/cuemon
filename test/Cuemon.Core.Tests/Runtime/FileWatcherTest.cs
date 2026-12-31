using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Runtime;
public class FileWatcherTest : Test
{
    public FileWatcherTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task HandleSignalingAsync_ShouldReadFile_WhileItIsBeingWritten()
    {
        var path = System.IO.Path.GetTempFileName();
        try
        {
            using (var sut = new SignalingFileWatcher(path))
            {
                var changes = 0;
                sut.Changed += (_, _) => changes++;
                await sut.SignalAsync();
                using (var writer = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Read)) // same access as File.WriteAllText
                {
                    writer.WriteByte(42);
                    writer.Flush();
                    await sut.SignalAsync();
                }

                Assert.Equal(1, changes);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task HandleSignalingAsync_ShouldCompareWithLastKnownContent_WhenFileWasAbsent()
    {
        var path = System.IO.Path.GetTempFileName();
        try
        {
            using (var sut = new SignalingFileWatcher(path))
            {
                var changes = 0;
                sut.Changed += (_, _) => changes++;
                File.WriteAllText(path, "first");
                await sut.SignalAsync();
                File.Delete(path);
                await sut.SignalAsync();
                Assert.Equal(0, changes);

                File.WriteAllText(path, "second");
                await sut.SignalAsync();
                Assert.Equal(1, changes);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task HandleSignalingAsync_ShouldNotSignal_WhenDirectoryIsAbsent()
    {
        using (var sut = new SignalingFileWatcher(System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"), "absent.txt")))
        {
            var changes = 0;
            sut.Changed += (_, _) => changes++;

            await sut.SignalAsync();

            Assert.Equal(0, changes);
            Assert.Null(sut.Checksum);
        }
    }

    [Fact]
    public async Task HandleSignalingAsync_ShouldKeepLastValidState_WhenFileCannotBeRead()
    {
        var path = System.IO.Path.GetTempFileName();
        try
        {
            using (var sut = new SignalingFileWatcher(path))
            {
                var changes = 0;
                sut.Changed += (_, _) => changes++;
                await sut.SignalAsync();
                var checksum = sut.Checksum;
                var utcLastModified = sut.UtcLastModified;

                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    await Assert.ThrowsAnyAsync<IOException>(() => sut.SignalAsync()); // not the same as an absent file
                }
                await sut.SignalAsync();

                Assert.Equal(checksum, sut.Checksum);
                Assert.Equal(utcLastModified, sut.UtcLastModified);
                Assert.Equal(0, changes);

                File.WriteAllText(path, "changed");
                await sut.SignalAsync();
                await sut.SignalAsync();
                Assert.Equal(1, changes);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task HandleSignalingAsync_ShouldNotKeepFileOpen_WhenChangedIsRaised()
    {
        var path = System.IO.Path.GetTempFileName();
        try
        {
            using (var sut = new SignalingFileWatcher(path))
            {
                var changes = 0;
                sut.Changed += (_, _) =>
                {
                    using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { changes++; }
                };
                await sut.SignalAsync();
                File.WriteAllText(path, "changed");
                await sut.SignalAsync();

                Assert.Equal(1, changes);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public async Task HandleSignalingAsync_ShouldOnlySignalAgain_WhenSubscriberFailsAndFileIsRead(bool readFile, int expected)
    {
        var path = System.IO.Path.GetTempFileName();
        try
        {
            using (var sut = new SignalingFileWatcher(path, readFile))
            {
                var changes = 0;
                sut.Changed += (_, _) =>
                {
                    if (++changes == 1) { throw new ArithmeticException(); }
                };
                await sut.SignalAsync();
                File.WriteAllText(path, "changed");
                File.SetLastWriteTimeUtc(path, sut.UtcLastModified.AddMinutes(1));

                await Assert.ThrowsAsync<ArithmeticException>(() => sut.SignalAsync());
                await sut.SignalAsync();
                await sut.SignalAsync();

                Assert.Equal(expected, changes);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task HandleSignalingAsync_ShouldHaveTimeOfLatestWrite_WhenFileIsWrittenWhileItIsRead()
    {
        const int attempts = 24;
        var path = System.IO.Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, new byte[8 * 1024 * 1024]);
            using (var sut = new SignalingFileWatcher(path))
            {
                await sut.SignalAsync();
                var stopwatch = Stopwatch.StartNew();
                await sut.SignalAsync();
                var duration = stopwatch.Elapsed;

                for (var i = 0; i < attempts; i++) // nothing signals that the file is being read; hence the write is made at different times
                {
                    Append(path);
                    File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(-1));
                    using (var started = new ManualResetEventSlim())
                    {
                        var observation = Task.Run(() =>
                        {
                            started.Set();
                            return sut.SignalAsync();
                        });
                        Assert.True(started.Wait(TimeSpan.FromSeconds(30)));
                        stopwatch.Restart();
                        SpinWait.SpinUntil(() => stopwatch.Elapsed.Ticks >= duration.Ticks * i / attempts);
                        Append(path);
                        await observation;
                    }
                    await sut.SignalAsync(); // a write that was too late to be read is a change of its own

                    Assert.Equal(File.GetLastWriteTimeUtc(path), sut.UtcLastModified);
                }
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void Append(string path)
    {
        using (var writer = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
        {
            writer.WriteByte(42);
        }
    }

    private sealed class SignalingFileWatcher : FileWatcher
    {
        public SignalingFileWatcher(string path, bool readFile = true) : base(path, readFile)
        {
        }

        public Task SignalAsync()
        {
            return HandleSignalingAsync();
        }
    }
}
