using System;
using System.IO;
using System.Threading.Tasks;
using Cuemon.Security;

namespace Cuemon.Runtime;
/// <summary>
/// Provides a watcher implementation designed to monitor and signal changes applied to a file by raising the <see cref="Watcher.Changed"/> event.
/// </summary>
/// <seealso cref="Watcher" />
public class FileWatcher : Watcher
{
#if NET10_0_OR_GREATER
    private readonly System.Threading.Lock _lock = new();
#else
    private readonly object _lock = new();
#endif

    /// <summary>
    /// Initializes a new instance of the <see cref="FileWatcher"/> class.
    /// </summary>
    /// <param name="path">The file to monitor, in standard or Universal Naming Convention (UNC) notation.</param>
    /// <param name="readFile">if set to <c>true</c> the file specified in <paramref name="path"/> will be opened and a checksum will be computed using <see cref="CyclicRedundancyCheck64"/> algorithm.</param>
    /// <param name="setup">The <see cref="WatcherOptions" /> which may be configured.</param>
    public FileWatcher(string path, bool readFile = false, Action<WatcherOptions> setup = null) : base(setup)
    {
        Validator.ThrowIfNullOrWhitespace(path);
        Path = path;
        ReadFile = readFile;
        UtcCreated = UtcLastModified;
        Checksum = null;
    }

    /// <summary>
    /// Gets the checksum that is associated with the file specified in <see cref="Path"/>.
    /// </summary>
    /// <value>The checksum that is associated with the file specified in <see cref="Path"/>.</value>
    /// <remarks>If <see cref="ReadFile"/> is <c>false</c> this property will remain <c>null</c>.</remarks>
    public string Checksum { get; private set; }

    /// <summary>
    /// Gets the time, in Coordinated Universal Time (UTC), when this instance was created.
    /// </summary>
    /// <value>The time, in Coordinated Universal Time (UTC), when this instance was created.</value>
    public DateTime UtcCreated { get; }

    /// <summary>
    /// Gets the path of the file to watch.
    /// </summary>
    /// <value>The path to monitor.</value>
    public string Path { get; }

    /// <summary>
    /// Gets a value indicating whether the file specified in <see cref="Path"/> will be opened, read and assign the computed value to <see cref="Checksum"/>.
    /// </summary>
    /// <value><c>true</c> if the file specified in <see cref="Path"/> will be opened, read and assign the computed value to <see cref="Checksum"/>; otherwise, <c>false</c>.</value>
    public bool ReadFile { get; }

    /// <summary>
    /// Handles the signaling of this <see cref="FileWatcher" />.
    /// </summary>
    /// <returns>The task object representing the asynchronous operation.</returns>
    /// <remarks>
    /// A file that is absent is not a change. When <see cref="ReadFile"/> is <c>true</c>, the first content that is read becomes the baseline, and content read while the file is being written may be signaled as a change of its own.
    /// <para>When a subscriber of <see cref="Watcher.Changed"/> fails and the event is not postponed, the change is raised again by the next observation if <see cref="ReadFile"/> is <c>true</c>. If <see cref="ReadFile"/> is <c>false</c>, the change is not raised again, as the time of last write is stored before the event is raised.</para>
    /// </remarks>
    protected override Task HandleSignalingAsync()
    {
        lock (_lock)
        {
            var utcLastModified = File.GetLastWriteTimeUtc(Path);
            if (ReadFile)
            {
                var currentChecksum = ComputeChecksum();
                if (currentChecksum == null) { return Task.CompletedTask; } // a file that comes back is compared with the last known checksum

                Checksum ??= currentChecksum;
                if (!Checksum.Equals(currentChecksum, StringComparison.OrdinalIgnoreCase))
                {
                    var utcLastModifiedAfterRead = File.GetLastWriteTimeUtc(Path); // what was read can include a write made in the meantime
                    SetUtcLastModified(utcLastModifiedAfterRead > utcLastModified ? utcLastModifiedAfterRead : utcLastModified); // the former is in the year 1601 if the file was deleted in the meantime
                    OnChangedRaised();
                }
                Checksum = currentChecksum;
            }
            else if (utcLastModified > UtcLastModified)
            {
                SetUtcLastModified(utcLastModified);
                OnChangedRaised();
            }
        }
        return Task.CompletedTask;
    }

    private string ComputeChecksum()
    {
        try
        {
            using (var stream = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) // neither fails because of a writer nor gets in the way of one
            {
                return HashFactory.CreateCrc64().ComputeHash(stream).ToHexadecimalString();
            }
        }
        catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException) // any other failure is not the same as an absent file, and is left to the caller
        {
            return null;
        }
    }
}
