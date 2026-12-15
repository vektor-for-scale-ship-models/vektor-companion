using System.Buffers.Binary;
using System.Text;
using System.Threading.Channels;
using Vektor.Desktop.Services;
using Vektor.Desktop.Models;

internal static class TimedActionDeviceChecks
{
    public static async Task<int> RunAsync()
    {
        var provider = new Controller();
        PlatformSerialPorts.Register(provider);
        await using var connection = new MavlinkConnection();
        try
        {
            var heartbeat = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            connection.HeartbeatReceived += _ => heartbeat.TrySetResult();
            await connection.ConnectAsync("test:firmware", 115200);
            await heartbeat.Task.WaitAsync(TimeSpan.FromSeconds(5));
            connection.BeginVehicleSession();
            using var parameters = new MavlinkParameterService(connection);
            using var service = new SequencerDeviceService(connection, parameters, () => 1);
            var initial = await service.ReadTimedActionAsync();
            var desired = initial with { Pwm = 2, DurationMs = 2500, Start = 2 };
            var result = await service.SaveTimedActionAsync(desired, initial);
            if (result != desired || provider.Values["SEQ_START"] != 2 ||
                !provider.Writes.SequenceEqual(new[] { ("SEQ_START", 0), ("SEQ_PWM", 2), ("SEQ_IDLE", 1500),
                    ("SEQ_VALUE", 1700), ("SEQ_MS", 2500), ("SEQ_START", 2) }))
                throw new Exception("Timed-action save did not disable first, verify fields and enable last.");

            provider.Writes.Clear();
            provider.Values["SEQ_VALUE"] = 1800; // A second editor changed the device.
            try { await service.SaveTimedActionAsync(desired, desired); throw new Exception("Overwrote stale timed-action settings"); }
            catch (IOException) { }
            if (provider.Writes.Count != 0) throw new Exception("Stale preflight performed writes");

            var current = await service.ReadTimedActionAsync();
            provider.Reject = "SEQ_MS";
            try { await service.SaveTimedActionAsync(current with { DurationMs = 3000 }, current); throw new Exception("Accepted rejected parameter"); }
            catch (IOException) { }
            if (provider.Values["SEQ_START"] != 0 || provider.Writes.Any(write => write == ("SEQ_START", 2)))
                throw new Exception("Failed timed-action save reenabled incomplete settings");
            // Staging another track reads hidden settings without writing capacity
            // or stopping the existing boot loop. Save grows capacity transactionally.
            provider.Reject = null;
            var actualCapacity = new SequencerCapabilities(1, 16, 8, 16);
            var expandedCapacity = actualCapacity with { LaneCount = 2 };
            var sequence = VektorSequencerProtocol.Empty();
            sequence.Lanes[0].Enabled = sequence.Lanes[0].Independent = sequence.Lanes[0].Autostart = true;
            sequence.Lanes[0].Blocks.Add(new(SequenceBlockKind.Ramp, 3500, 1800, 1000));
            sequence.Lanes[1].Independent = true;
            sequence.Lanes[1].IdleValue = 1650;
            sequence.Lanes[1].Blocks.Add(new(SequenceBlockKind.Wait, 1000));
            foreach (var pair in VektorSequencerProtocol.ParameterValues(sequence, expandedCapacity))
                provider.Values[pair.Key] = int.Parse(pair.Value);
            provider.Values["SEQ_ENABLE"] = 1;
            provider.Values["SEQ_TRACKS"] = 1;
            provider.Values["SEQ_SLOTS"] = 8;
            provider.Writes.Clear();
            var original = await service.ReadAsync(actualCapacity);
            var restored = await service.ReadAsync(expandedCapacity, actualCapacity);
            if (provider.Writes.Count != 0 || provider.Values["SEQ_TRACKS"] != 1 ||
                restored.Document.Lanes[1].IdleValue != 1650 || restored.Document.Lanes[1].Blocks.Count != 1)
                throw new Exception("Reading a new draft track wrote device settings or lost hidden configuration.");
            restored.Document.Lanes[1].Enabled = true;
            var saved = await service.SaveAsync(restored.Document, expandedCapacity,
                VektorSequencerProtocol.ParameterValues(original.Document, actualCapacity), actualCapacity);
            if (provider.Values["SEQ_TRACKS"] != 2 || provider.Values["SEQ_ENABLE"] != 1 ||
                provider.Writes[0] != ("SEQ_ENABLE", 0) || provider.Writes[1] != ("SEQ_TRACKS", 2) ||
                provider.Writes[^1] != ("SEQ_ENABLE", 1) || saved.Document.Lanes[1].IdleValue != 1650 ||
                saved.Document.Lanes[1].Blocks.Single().Slot != restored.Document.Lanes[1].Blocks.Single().Slot)
                throw new Exception("Track expansion failed to preserve hidden settings or verify before restoring enable.");
            provider.Writes.Clear();
            provider.Values["SEQ_TRACKS"] = 1;
            try
            {
                await service.SaveAsync(saved.Document, expandedCapacity,
                    VektorSequencerProtocol.ParameterValues(saved.Document, expandedCapacity), expandedCapacity);
                throw new Exception("Saved over externally changed track capacity");
            }
            catch (IOException) { }
            if (provider.Writes.Count != 0) throw new Exception("Stale capacity performed writes");
            var baseline = await service.ReadAsync(actualCapacity);
            provider.Reject = "SEQ_TRACKS";
            try
            {
                await service.SaveAsync(saved.Document, expandedCapacity,
                    VektorSequencerProtocol.ParameterValues(baseline.Document, actualCapacity), actualCapacity);
                throw new Exception("Accepted rejected capacity write");
            }
            catch (IOException) { }
            if (provider.Values["SEQ_ENABLE"] != 0 || provider.Writes.Any(write => write == ("SEQ_ENABLE", 1)))
                throw new Exception("Failed expansion enabled incomplete configuration");
            // Block-pool growth is independent of track growth. A saved block
            // beyond the old eight-slot boundary must be restored and retained.
            provider.Reject = null;
            var largerPool = actualCapacity with { TotalBlocks = 16 };
            var blockDocument = VektorSequencerProtocol.Empty();
            blockDocument.Lanes[0].Enabled = blockDocument.Lanes[0].Independent = blockDocument.Lanes[0].Autostart = true;
            blockDocument.Lanes[0].Blocks.Add(new(SequenceBlockKind.Ramp, 3500, 1800, 1000) { Slot = 1 });
            blockDocument.Lanes[0].Blocks.Add(new(SequenceBlockKind.Wait, 1000) { Slot = 9 });
            var blockValues = VektorSequencerProtocol.ParameterValues(blockDocument, largerPool);
            void ResetBlockPool()
            {
                foreach (var pair in blockValues) provider.Values[pair.Key] = int.Parse(pair.Value);
                provider.Values["SEQ_ENABLE"] = provider.Values["SEQ_TRACKS"] = 1;
                provider.Values["SEQ_SLOTS"] = 8;
                provider.Writes.Clear();
            }
            ResetBlockPool();
            var smallPool = await service.ReadAsync(actualCapacity);
            var largePool = await service.ReadAsync(largerPool, actualCapacity);
            if (smallPool.Document.Lanes[0].Blocks.Count != 1 || largePool.Document.Lanes[0].Blocks.Count != 2 ||
                largePool.Document.Lanes[0].Blocks[1].Slot != 9 || provider.Writes.Count != 0 || provider.Values["SEQ_SLOTS"] != 8)
                throw new Exception("Draft block-pool expansion failed to restore hidden blocks without writes.");
            largePool.Document.Lanes[0].Blocks.Add(new(SequenceBlockKind.Set, 1000, 0, 1600));
            var poolSaved = await service.SaveAsync(largePool.Document, largerPool,
                VektorSequencerProtocol.ParameterValues(smallPool.Document, actualCapacity), actualCapacity);
            if (provider.Values["SEQ_SLOTS"] != 16 || provider.Values["SEQ_ENABLE"] != 1 ||
                provider.Writes[0] != ("SEQ_ENABLE", 0) || provider.Writes[1] != ("SEQ_SLOTS", 16) ||
                provider.Writes[^1] != ("SEQ_ENABLE", 1) || poolSaved.Document.Lanes[0].Blocks[1].Slot != 9 ||
                poolSaved.Document.Lanes[0].Blocks.Count != 3)
                throw new Exception("Block pool was not expanded and verified with hidden slot IDs retained.");
            ResetBlockPool();
            provider.Reject = "SEQ_SLOTS";
            try
            {
                await service.SaveAsync(largePool.Document, largerPool,
                    VektorSequencerProtocol.ParameterValues(smallPool.Document, actualCapacity), actualCapacity);
                throw new Exception("Accepted rejected block capacity write");
            }
            catch (IOException) { }
            if (provider.Values["SEQ_ENABLE"] != 0 || provider.Writes.Any(write => write == ("SEQ_ENABLE", 1)))
                throw new Exception("Failed block-pool expansion enabled incomplete configuration");
            return 10;
        }
        finally { PlatformSerialPorts.Unregister(provider); }
    }

    // In-memory serial firmware peer exercises the real MAVLink codec and typed
    // parameter read/write service without sockets or a physical controller.
    private sealed class Controller : Stream, IPlatformSerialPortProvider
    {
        private readonly Channel<byte> _incoming = Channel.CreateUnbounded<byte>();
        private readonly MavlinkCodec _codec = new();
        private byte _sequence;
        public readonly Dictionary<string, int> Values = new()
        {
            ["SEQ_PWM"] = 1, ["SEQ_IDLE"] = 1500, ["SEQ_VALUE"] = 1700, ["SEQ_MS"] = 1000, ["SEQ_START"] = 1
        };
        public readonly List<(string, int)> Writes = [];
        public string? Reject;
        public IReadOnlyList<SerialEndpointInfo> GetPorts() => [new("test:firmware", "In-memory firmware")];
        public bool CanOpen(string endpoint) => endpoint == "test:firmware";
        public Task<Stream> OpenAsync(string endpoint, int baudRate, CancellationToken cancellationToken)
        {
            Send(0, [0, 0, 0, 0, 12, 3, 0, 4, 3], 50);
            return Task.FromResult<Stream>(this);
        }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var first = await _incoming.Reader.ReadAsync(cancellationToken);
            buffer.Span[0] = first;
            var count = 1;
            while (count < buffer.Length && _incoming.Reader.TryRead(out var value)) buffer.Span[count++] = value;
            return count;
        }
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            foreach (var frame in _codec.Feed(buffer.Span))
            {
                if (frame.MessageId is not (20 or 23)) continue;
                var name = Encoding.ASCII.GetString(frame.Payload, frame.MessageId == 20 ? 4 : 6, 16).TrimEnd('\0');
                if (!Values.ContainsKey(name)) throw new Exception("Unexpected parameter request: " + name);
                if (frame.MessageId == 23)
                {
                    var value = (int)BitConverter.ToSingle(frame.Payload, 0);
                    Writes.Add((name, value));
                    if (name != Reject) Values[name] = value;
                }
                var response = new byte[25];
                BinaryPrimitives.WriteSingleLittleEndian(response, Values[name]);
                BinaryPrimitives.WriteUInt16LittleEndian(response.AsSpan(4), 5);
                Encoding.ASCII.GetBytes(name).CopyTo(response, 8);
                response[24] = name == "SEQ_MS" || name.Contains("NAME", StringComparison.Ordinal) || name.EndsWith("_DUR", StringComparison.Ordinal)
                    ? MavlinkParamType.Int32 : MavlinkParamType.Int16;
                Send(22, response, 220);
            }
            return ValueTask.CompletedTask;
        }
        private void Send(byte id, byte[] payload, byte extra)
        {
            var packet = new byte[payload.Length + 8];
            packet[0] = 0xfe; packet[1] = (byte)payload.Length; packet[2] = _sequence++;
            packet[3] = 42; packet[4] = 1; packet[5] = id; payload.CopyTo(packet, 6);
            ushort crc = 0xffff;
            foreach (var value in packet.AsSpan(1, payload.Length + 5)) Accumulate(value);
            Accumulate(extra);
            BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(payload.Length + 6), crc);
            foreach (var value in packet) _incoming.Writer.TryWrite(value);
            void Accumulate(byte value)
            {
                var tmp = (byte)(value ^ (crc & 0xff)); tmp ^= (byte)(tmp << 4);
                crc = (ushort)((crc >> 8) ^ (tmp << 8) ^ (tmp << 3) ^ (tmp >> 4));
            }
        }
        public override bool CanRead => true;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => WriteAsync(buffer.AsMemory(offset, count)).GetAwaiter().GetResult();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
