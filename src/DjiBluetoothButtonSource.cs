using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace DjiMicBattery
{
    // Original Mic Mini SPP status format documented at github.com/jtc268/dji-mic-mini-action-button.
    // Audio payload is skipped. Only CRC-valid status and discrete linking-button pulses leave this reader.
    internal sealed class DjiBluetoothStatusDecoder
    {
        private readonly byte[] status = new byte[22];
        private int count;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private long lastPulse = -1000;
        public int ValidStatusCount { get; private set; }

        public static int ButtonEvent(byte[] message)
        {
            if (message == null || message.Length != 22 || message[0] != 0x55 ||
                (message[1] & 0x7f) != 22 || message[7] != 1 || message[8] != 0x77) return -1;
            int crc = 0x77;
            for (int i = 10; i < message.Length; i++)
            {
                crc ^= message[i];
                for (int bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ ((crc & 1) == 1 ? 0x8c : 0);
            }
            return crc == message[9] ? message[12] : -1;
        }

        private void StatusByte(byte value, Action press)
        {
            if (count == status.Length)
            {
                Buffer.BlockCopy(status, 1, status, 0, status.Length - 1);
                count--;
            }
            status[count++] = value;
            if (count < status.Length) return;
            int state = ButtonEvent(status);
            if (state < 0) return;
            count = 0;
            ValidStatusCount++;
            long now = clock.ElapsedMilliseconds;
            if (state != 1 || now - lastPulse <= 500) return;
            lastPulse = now;
            press();
        }

        public void Read(Stream stream, Action press)
        {
            var payload = new byte[8 * 125 + 1023];
            while (true)
            {
                int marker = stream.ReadByte();
                if (marker < 0) return;
                if (marker != 0xaa) continue;
                int hi = stream.ReadByte(), lo = stream.ReadByte();
                if (lo < 0 || hi < 0) return;
                int frames = hi >> 2;
                if (frames > 8) continue;
                int size = frames * 125 + ((hi & 3) << 8) + lo;
                int offset = 0;
                while (offset < size)
                {
                    int bytes = stream.Read(payload, offset, size - offset);
                    if (bytes <= 0) return;
                    offset += bytes;
                }
                if (stream.ReadByte() != 0xa5) continue;
                for (int i = 0; i < frames; i++)
                {
                    int start = i * 125;
                    if (payload[start + 6] == 0x55 && payload[start + 10] == 0x10)
                        StatusByte(payload[start + 11], press);
                }
            }
        }
    }

    internal sealed class DjiSppEndPoint : EndPoint
    {
        private const int BthAddressFamily = 32;
        private readonly ulong device;
        private static readonly Guid SerialPort = new Guid("00001101-0000-1000-8000-00805f9b34fb");
        public DjiSppEndPoint(ulong device) { this.device = device; }
        public override AddressFamily AddressFamily { get { return (AddressFamily)BthAddressFamily; } }
        public override SocketAddress Serialize()
        {
            // Windows SOCKADDR_BTH is packed, with a service UUID and port zero for SDP lookup.
            var address = new SocketAddress(AddressFamily, 30);
            byte[] id = BitConverter.GetBytes(device);
            byte[] service = SerialPort.ToByteArray();
            for (int i = 0; i < id.Length; i++) address[i + 2] = id[i];
            for (int i = 0; i < service.Length; i++) address[i + 10] = service[i];
            return address;
        }
        public override EndPoint Create(SocketAddress address) { return new DjiSppEndPoint(device); }
    }

    internal sealed class DjiBluetoothButtonSource : IDisposable
    {
        public const string Label = "DJI Mic Mini · Bluetooth SPP";
        private readonly Control dispatcher;
        private readonly object sync = new object();
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private readonly Thread worker;
        private Socket socket;
        private volatile bool connected;
        private volatile string stage = "等待首代 Mic Mini";
        private volatile DjiBluetoothStatusDecoder decoder;
        public bool Connected { get { return connected; } }
        public string Summary
        {
            get
            {
                var current = decoder;
                return stage + " / 有效状态 " + (current == null ? 0 : current.ValidStatusCount);
            }
        }
        public event Action<DjiButtonReportState, string, string> InputReceived;

        public DjiBluetoothButtonSource(Control dispatcher)
        {
            this.dispatcher = dispatcher;
            worker = new Thread(Run) { IsBackground = true, Name = "DJI Mic Mini Bluetooth button" };
            worker.Start();
        }

        private void Run()
        {
            try
            {
                while (!stop.WaitOne(0))
                {
                    try
                    {
                        foreach (var item in BluetoothBatteryReader.ReadAll())
                        {
                            if (item.ProductName != "DJI Mic Mini") continue;
                            var match = Regex.Match(item.InstanceId, @"&([0-9a-fA-F]{12})_");
                            if (!match.Success) continue;
                            Listen(ulong.Parse(match.Groups[1].Value, NumberStyles.HexNumber));
                            break;
                        }
                    }
                    catch (SocketException ex) { stage = "RFCOMM " + ex.ErrorCode; }
                    catch (IOException ex) { stage = "RFCOMM " + ex.GetType().Name; }
                    catch (ObjectDisposedException) { if (stop.WaitOne(0)) return; }
                    finally { connected = false; }
                    if (stop.WaitOne(4000)) break;
                }
            }
            finally { stop.Dispose(); }
        }

        private void Listen(ulong address)
        {
            var target = new DjiSppEndPoint(address);
            using (var client = new Socket(target.AddressFamily, SocketType.Stream, (ProtocolType)3))
            {
                lock (sync)
                {
                    if (stop.WaitOne(0)) return;
                    socket = client;
                }
                try
                {
                    client.Connect(target);
                    connected = true;
                    stage = "已连接 SPP";
                    var current = new DjiBluetoothStatusDecoder();
                    decoder = current;
                    using (var stream = new BufferedStream(new NetworkStream(client), 4096))
                        current.Read(stream, NotifyPress);
                    stage = "SPP 连接已关闭";
                }
                finally { lock (sync) socket = null; }
            }
        }

        private void NotifyPress()
        {
            try
            {
                dispatcher.BeginInvoke((Action)delegate
                {
                    var handler = InputReceived;
                    if (handler != null) handler(DjiButtonReportState.Pulse, Label, "CRC OK / event=01");
                });
            }
            catch (InvalidOperationException) { }
        }

        public void Dispose()
        {
            lock (sync)
            {
                stop.Set();
                if (socket != null) socket.Dispose();
            }
            worker.Join(1000);
        }
    }
}
