using Game.Simulation.Input;

namespace Game.Simulation.Netcode
{
    /// <summary>
    /// اللي ينرسل في الشبكة: مدخلات يد وحدة لعدة إطارات متتالية.
    /// كل حزمة تعيد إرسال آخر الإطارات اللي ما تأكد وصولها، فلو ضاعت حزمة، اللي بعدها تعوضها
    /// (ما نحتاج إعادة إرسال ولا انتظار).
    /// </summary>
    public sealed class InputPacket
    {
        /// <summary>رقم اليد اللي هذي مدخلاتها.</summary>
        public int Controller;
        /// <summary>رقم الإطار لأول عنصر في Inputs.</summary>
        public int StartFrame;
        public PlayerInput[] Inputs;
        /// <summary>إطار المرسل الحالي (لمزامنة الوقت بين الطرفين).</summary>
        public int SenderFrame;
        /// <summary>آخر إطار وصل المرسل من مدخلاتنا (عشان نوقف نعيد إرساله).</summary>
        public int AckFrame;
    }
}
