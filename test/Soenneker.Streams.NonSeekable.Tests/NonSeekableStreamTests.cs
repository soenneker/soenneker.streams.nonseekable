using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Soenneker.Tests.Unit;

namespace Soenneker.Streams.NonSeekable.Tests;

public sealed class NonSeekableStreamTests : UnitTest
{
    [Test]
    public async ValueTask CopyTo_should_copy_only_the_remaining_bytes_and_respect_disposal()
    {
        using var inner = new MemoryStream("prefix-body"u8.ToArray()) { Position = 7 };
        using var destination = new MemoryStream();
        using var stream = new NonSeekableStream(inner, leaveOpen: true);
        stream.CopyTo(destination, 2);
        await Assert.That(Encoding.UTF8.GetString(destination.ToArray())).IsEqualTo("body");

        stream.Dispose();
        await Assert.That(() => stream.CopyTo(destination, 2)).Throws<ObjectDisposedException>();
        await Assert.That(inner.CanRead).IsTrue();
    }

    [Test]
    public async ValueTask Capabilities_should_be_read_only_and_non_seekable(CancellationToken cancellationToken)
    {
        await using var stream = new NonSeekableStream(new MemoryStream());

        await Assert.That(stream.CanRead).IsTrue();
        await Assert.That(stream.CanSeek).IsFalse();
        await Assert.That(stream.CanWrite).IsFalse();
    }

    [Test]
    public async ValueTask Read_should_forward_to_inner_stream(CancellationToken cancellationToken)
    {
        byte[] content = Encoding.UTF8.GetBytes("forward-only");
        await using var stream = new NonSeekableStream(new MemoryStream(content));
        var buffer = new byte[content.Length];

        int read = stream.Read(buffer.AsSpan());

        await Assert.That(read).IsEqualTo(content.Length);
        await Assert.That(buffer).IsEquivalentTo(content);
    }

    [Test]
    public async ValueTask ReadAsync_should_forward_to_inner_stream(CancellationToken cancellationToken)
    {
        byte[] content = Encoding.UTF8.GetBytes("asynchronous");
        await using var stream = new NonSeekableStream(new MemoryStream(content));
        var buffer = new byte[content.Length];

        int read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken: cancellationToken);

        await Assert.That(read).IsEqualTo(content.Length);
        await Assert.That(buffer).IsEquivalentTo(content);
    }

    [Test]
    public async ValueTask Unsupported_operations_should_throw(CancellationToken cancellationToken)
    {
        await using var stream = new NonSeekableStream(new MemoryStream());

        await Assert.That(() => stream.Length).Throws<NotSupportedException>();
        await Assert.That(() => stream.Position).Throws<NotSupportedException>();
        await Assert.That(() => stream.Position = 0).Throws<NotSupportedException>();
        await Assert.That(() => stream.Seek(0, SeekOrigin.Begin)).Throws<NotSupportedException>();
        await Assert.That(() => stream.SetLength(0)).Throws<NotSupportedException>();
        await Assert.That(() => stream.WriteByte(0)).Throws<NotSupportedException>();
    }

    [Test]
    public async ValueTask Dispose_should_dispose_inner_stream_by_default(CancellationToken cancellationToken)
    {
        var inner = new TrackingMemoryStream();
        var stream = new NonSeekableStream(inner);

        await stream.DisposeAsync();

        await Assert.That(inner.WasDisposed).IsTrue();
        await Assert.That(stream.CanRead).IsFalse();
    }

    [Test]
    public async ValueTask LeaveOpen_should_preserve_inner_stream(CancellationToken cancellationToken)
    {
        var inner = new TrackingMemoryStream();
        await using (var stream = new NonSeekableStream(inner, leaveOpen: true))
        {
            await Assert.That(stream.CanRead).IsTrue();
        }

        await Assert.That(inner.WasDisposed).IsFalse();
        inner.WriteByte(1);
        inner.Dispose();
    }

    [Test]
    public async ValueTask Disposed_wrapper_should_not_read_when_inner_is_left_open(CancellationToken cancellationToken)
    {
        var inner = new MemoryStream([1]);
        var stream = new NonSeekableStream(inner, leaveOpen: true);
        await stream.DisposeAsync();

        await Assert.That(() => stream.ReadByte()).Throws<ObjectDisposedException>();
        await Assert.That(inner.ReadByte()).IsEqualTo(1);

        inner.Dispose();
    }

    [Test]
    public async ValueTask Null_inner_stream_should_throw(CancellationToken cancellationToken)
    {
        await Assert.That(() => new NonSeekableStream(null!)).Throws<ArgumentNullException>();
    }

    private sealed class TrackingMemoryStream : MemoryStream
    {
        public bool WasDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            WasDisposed = true;
            base.Dispose(disposing);
        }
    }
}
