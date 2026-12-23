using System;
using Game.Simulation.Input;

namespace Game.Simulation.Netcode
{
    /// <summary>
    /// تحويل InputPacket لبايتات وبالعكس، لأي وسيلة نقل (WebSocket، WebRTC، Steam).
    /// الترتيب ثابت وLittle-endian يدوي، فيطلع نفس البايتات على أي جهاز ومتصفح.
    /// القراءة تفترض إن البايتات جاية من طرف ما نثق فيه: أي حزمة ناقصة أو غريبة ترجع null وما تنقبل.
    /// </summary>
    public static class InputPacketCodec
    {
        public const byte Version = 1;
        /// <summary>أقصى إطارات في حزمة وحدة (الجلسة تعيد إرسال اللي ما تأكد، وما نبي حزمة ضخمة).</summary>
        public const int MaxInputs = 120;
        private const int HeaderSize = 1 + 1 + 4 + 1 + 4 + 4 + 2 + 4 + 8;   // 29
        private const int InputSize = 6;

        /// <summary>أكبر حجم ممكن لحزمة (للحجز المسبق).</summary>
        public static int MaxSize => HeaderSize + MaxInputs * InputSize;

        /// <summary>يكتب الحزمة في buffer ويرجع عدد البايتات. يرمي خطأ لو الحزمة نفسها غلط (خلل عندنا، مو من الشبكة).</summary>
        public static int Write(InputPacket packet, byte[] buffer) => Write(packet, buffer, 0) ;

        /// <summary>يكتب من offset داخل buffer، ويرجع عدد البايتات المكتوبة.</summary>
        public static int Write(InputPacket packet, byte[] buffer, int offset)
        {
            if (packet == null) throw new ArgumentNullException(nameof(packet));
            int count = packet.Inputs?.Length ?? 0;
            if (count > MaxInputs) throw new ArgumentException($"packet has {count} inputs, max {MaxInputs}");
            if (packet.Controller < 0 || packet.Controller > byte.MaxValue) throw new ArgumentException("controller out of range");
            int size = HeaderSize + count * InputSize;
            if (buffer == null || offset < 0 || buffer.Length - offset < size) throw new ArgumentException($"buffer needs {size} bytes");

            int o = offset;
            buffer[o++] = Version;
            buffer[o++] = (byte)packet.Controller;
            o = PutInt(buffer, o, packet.StartFrame);
            buffer[o++] = (byte)count;
            o = PutInt(buffer, o, packet.SenderFrame);
            o = PutInt(buffer, o, packet.AckFrame);
            short adv = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, packet.SenderAdvantage));
            buffer[o++] = (byte)adv; buffer[o++] = (byte)(adv >> 8);
            o = PutInt(buffer, o, packet.CheckFrame);
            ulong h = packet.CheckHash;
            for (int i = 0; i < 8; i++) buffer[o++] = (byte)(h >> (8 * i));
            for (int i = 0; i < count; i++)
            {
                var input = packet.Inputs[i];
                buffer[o++] = (byte)input.MoveX;
                buffer[o++] = (byte)input.MoveY;
                buffer[o++] = (byte)input.SwitchX;
                buffer[o++] = (byte)input.SwitchY;
                ushort b = (ushort)input.Buttons;
                buffer[o++] = (byte)b; buffer[o++] = (byte)(b >> 8);
            }
            return o - offset;
        }

        public static byte[] Encode(InputPacket packet)
        {
            var buffer = new byte[HeaderSize + (packet?.Inputs?.Length ?? 0) * InputSize];
            Write(packet, buffer);
            return buffer;
        }

        /// <summary>
        /// يقرأ حزمة. يرجع null لو البايتات ما تمثل حزمة سليمة (نسخة ثانية، طول غلط، يد خارج المدى،
        /// أرقام إطارات سالبة، محاور -128، أو أزرار غير معروفة).
        /// </summary>
        public static InputPacket Read(byte[] data, int length, int maxController) => Read(data, 0, length, maxController);

        /// <summary>نفس Read بس الحزمة تبدأ من offset داخل data (بدون نسخ).</summary>
        public static InputPacket Read(byte[] data, int offset, int length, int maxController)
        {
            if (data == null || offset < 0 || length < HeaderSize || offset + length > data.Length) return null;
            int o = offset;
            if (data[o++] != Version) return null;
            int controller = data[o++];
            if (controller > maxController) return null;
            int start = GetInt(data, ref o);
            int count = data[o++];
            if (count > MaxInputs || length != HeaderSize + count * InputSize) return null;
            int sender = GetInt(data, ref o);
            int ack = GetInt(data, ref o);
            int adv = (short)(data[o] | (data[o + 1] << 8)); o += 2;
            int check = GetInt(data, ref o);
            ulong hash = 0;
            for (int i = 0; i < 8; i++) hash |= (ulong)data[o++] << (8 * i);
            if (start < 0 || sender < 0 || ack < -1 || check < 0) return null;

            const ushort known = (ushort)(InputButtons.Pass | InputButtons.Shoot | InputButtons.Deke | InputButtons.Protect | InputButtons.Turbo | InputButtons.Power);
            var inputs = new PlayerInput[count];
            for (int i = 0; i < count; i++)
            {
                sbyte mx = (sbyte)data[o++], my = (sbyte)data[o++], sx = (sbyte)data[o++], sy = (sbyte)data[o++];
                ushort b = (ushort)(data[o] | (data[o + 1] << 8)); o += 2;
                if (mx == sbyte.MinValue || my == sbyte.MinValue || sx == sbyte.MinValue || sy == sbyte.MinValue) return null;
                if ((b & ~known) != 0) return null;
                inputs[i] = new PlayerInput(mx, my, sx, sy, (InputButtons)b);
            }
            return new InputPacket
            {
                Controller = controller, StartFrame = start, Inputs = inputs, SenderFrame = sender,
                AckFrame = ack, SenderAdvantage = adv, CheckFrame = check, CheckHash = hash,
            };
        }

        private static int PutInt(byte[] b, int o, int v)
        {
            b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); b[o + 2] = (byte)(v >> 16); b[o + 3] = (byte)(v >> 24);
            return o + 4;
        }

        private static int GetInt(byte[] b, ref int o)
        {
            int v = b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24);
            o += 4;
            return v;
        }
    }
}
