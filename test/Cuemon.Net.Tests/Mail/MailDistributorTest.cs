using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Mail;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Cuemon.Collections.Generic;
using Xunit;

namespace Cuemon.Net.Mail;
[Collection(nameof(PartitionerDefaultsCollection))]
public class MailDistributorTest : Test
{
    public MailDistributorTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task SendAsync_ShouldBatchMessagesAndRespectFilter()
    {
        var pickupDirectory = Path.Combine(Environment.CurrentDirectory, "MailPickup", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pickupDirectory);
        try
        {
            var carrierInvocations = 0;
            var sut = new MailDistributor(() =>
            {
                carrierInvocations++;
                return new SmtpClient()
                {
                    DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory,
                    PickupDirectoryLocation = pickupDirectory
                };
            }, 2);
            var mails = Enumerable.Range(1, 5).Select(CreateMailMessage).ToList();

            await sut.SendAsync(mails, message => message.Subject != "3");

            Assert.Equal(4, Directory.GetFiles(pickupDirectory).Length);
            Assert.Equal(3, carrierInvocations);
        }
        finally
        {
            Directory.Delete(pickupDirectory, true);
        }
    }

    [Fact]
    public async Task SendAsync_ShouldSkipRejectedShipmentsAndValidateArguments()
    {
        var pickupDirectory = Path.Combine(Environment.CurrentDirectory, "MailPickup", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pickupDirectory);
        try
        {
            var carrierInvocations = 0;
            var sut = new MailDistributor(() =>
            {
                carrierInvocations++;
                return new SmtpClient()
                {
                    DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory,
                    PickupDirectoryLocation = pickupDirectory
                };
            }, 1);

            await sut.SendAsync(new[] { CreateMailMessage(1), CreateMailMessage(2) }, _ => false);

            Assert.Empty(Directory.GetFiles(pickupDirectory));
            Assert.Equal(0, carrierInvocations);
            Assert.Throws<ArgumentNullException>(() => new MailDistributor(null));
            Assert.Throws<ArgumentOutOfRangeException>(() => new MailDistributor(() => new SmtpClient(), 0));
            await Assert.ThrowsAsync<ArgumentNullException>(() => sut.SendAsync((IEnumerable<MailMessage>)null));
            await Assert.ThrowsAsync<ArgumentNullException>(() => sut.SendOneAsync(null));
        }
        finally
        {
            Directory.Delete(pickupDirectory, true);
        }
    }

    [Fact]
    public async Task SendAsync_ShouldSendEveryMessage_WhenMailsCanOnlyBeEnumeratedOnce()
    {
        var pickupDirectory = Path.Combine(Environment.CurrentDirectory, "MailPickup", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pickupDirectory);
        try
        {
            var carrierInvocations = 0;
            var sut = new MailDistributor(() =>
            {
                carrierInvocations++;
                return new SmtpClient()
                {
                    DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory,
                    PickupDirectoryLocation = pickupDirectory
                };
            }, 3);
            var outbox = new Queue<MailMessage>(Enumerable.Range(1, 10).Select(CreateMailMessage));

            await sut.SendAsync(Drain(outbox));

            Assert.Equal(10, Directory.GetFiles(pickupDirectory).Length);
            Assert.Equal(4, carrierInvocations);
            Assert.Empty(outbox);
        }
        finally
        {
            Directory.Delete(pickupDirectory, true);
        }
    }

    [Fact]
    public async Task SendAsync_ShouldReleaseMails_WhenFilterFails()
    {
        var released = false;
        var sut = new MailDistributor(() => new SmtpClient(), 3);

        IEnumerable<MailMessage> Mails()
        {
            try
            {
                for (var i = 1; i <= 10; i++) { yield return CreateMailMessage(i); }
            }
            finally
            {
                released = true;
            }
        }

        await Assert.ThrowsAsync<FormatException>(() => sut.SendAsync(Mails(), mail => mail.Subject == "5" ? throw new FormatException() : true));

        Assert.True(released);
    }

    [Theory]
    [InlineData(1, PartitionerLifetime.Transient)]
    [InlineData(5, PartitionerLifetime.Scoped)]
    public async Task SendAsync_ShouldNotBeAffectedByApplicationWideDefaults(int partitionSize, PartitionerLifetime lifetime)
    {
        var defaultPartitionSize = PartitionerOptions.DefaultPartitionSize;
        var defaultPartitionLifetime = PartitionerOptions.DefaultPartitionLifetime;
        var pickupDirectory = Path.Combine(Environment.CurrentDirectory, "MailPickup", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pickupDirectory);
        try
        {
            PartitionerOptions.DefaultPartitionSize = partitionSize;
            PartitionerOptions.DefaultPartitionLifetime = lifetime;
            var carrierInvocations = 0;
            var mails = new Queue<MailMessage>(Enumerable.Range(1, 7).Select(CreateMailMessage));
            var sut = new MailDistributor(() =>
            {
                carrierInvocations++;
                return new SmtpClient()
                {
                    DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory,
                    PickupDirectoryLocation = pickupDirectory
                };
            }, 3);

            await sut.SendAsync(Drain());

            Assert.Equal(7, Directory.GetFiles(pickupDirectory).Length); // the distributor reads the queue once, whatever the application prefers
            Assert.Equal(3, carrierInvocations); // and uses its own delivery size

            IEnumerable<MailMessage> Drain()
            {
                while (mails.Count > 0) { yield return mails.Dequeue(); }
            }
        }
        finally
        {
            PartitionerOptions.DefaultPartitionSize = defaultPartitionSize;
            PartitionerOptions.DefaultPartitionLifetime = defaultPartitionLifetime;
            Directory.Delete(pickupDirectory, true);
        }
    }

    [Fact]
    public async Task SendAsync_ShouldReadAndReleaseMailsBeforeFirstMessageIsSent()
    {
        var pickupDirectory = Path.Combine(Environment.CurrentDirectory, "MailPickup", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pickupDirectory);
        try
        {
            var created = 0;
            var released = 0;
            var releasedWhenSending = new List<int>();
            var sut = new MailDistributor(() =>
            {
                releasedWhenSending.Add(released);
                return new SmtpClient()
                {
                    DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory,
                    PickupDirectoryLocation = pickupDirectory
                };
            }, 3);

            IEnumerable<MailMessage> Mails()
            {
                try
                {
                    for (var i = 1; i <= 7; i++)
                    {
                        created++;
                        yield return CreateMailMessage(i);
                    }
                }
                finally
                {
                    released++;
                }
            }

            await sut.SendAsync(Mails());

            Assert.Equal(7, Directory.GetFiles(pickupDirectory).Length);
            Assert.Equal(7, created); // each message is created, and disposed by the distributor, once
            Assert.Equal(new[] { 1, 1, 1 }, releasedWhenSending); // a lock or connection held by the mails is not in the way of a delivery
        }
        finally
        {
            Directory.Delete(pickupDirectory, true);
        }
    }

    private static IEnumerable<MailMessage> Drain(Queue<MailMessage> outbox)
    {
        while (outbox.Count > 0) { yield return outbox.Dequeue(); }
    }

    private static MailMessage CreateMailMessage(int id)
    {
        return new MailMessage("sender@example.com", $"receiver{id}@example.com", id.ToString(), $"body-{id}");
    }
}
