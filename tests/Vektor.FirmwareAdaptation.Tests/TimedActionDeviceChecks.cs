using System.Buffers.Binary;
using System.Text;
using System.Threading.Channels;
using Vektor.Desktop.Services;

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
            return 3;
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
                response[24] = name == "SEQ_MS" ? MavlinkParamType.Int32 : MavlinkParamType.Int16;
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
