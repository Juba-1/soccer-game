using Game.Simulation.Input;
using UnityEngine;
// نستورد النوعين اللي نحتاجهم بس: حزمة Input System فيها نوع اسمه PlayerInput يتعارض مع حقنا
using Gamepad = UnityEngine.InputSystem.Gamepad;
using Keyboard = UnityEngine.InputSystem.Keyboard;

namespace Game.Presentation.Input
{
    /// <summary>
    /// يقرأ أيادي التحكم والكيبورد ويحولها لمدخلات المحاكاة (GDD §3).
    /// يد سوني (DualShock/DualSense) ويد إكسبوكس كلها "Gamepad" في نظام Unity، فنفس الكود يخدمها:
    /// الزر السفلي = A / ✕، الأيسر = X / □، الأيمن = B / ○، العلوي = Y / △.
    ///
    /// توزيع اللاعبين (مؤقت لين تجي شاشة "اضغط للانضمام"):
    ///   اليد 0 = الكيبورد + أول يد موصولة.   اليد 1 = ثاني يد موصولة، وإلا الكمبيوتر (MatchRunner).
    /// </summary>
    public sealed class LocalInputReader
    {
        private int _lastPadCount = -1;

        /// <summary>
        /// "فيرسس" محلي بيد وحدة (D-079): الكيبورد للاعب الأول واليد للثاني. بدونه الكيبورد وأول يد للاعب الأول.
        /// </summary>
        public static bool SplitKeyboard;

        /// <summary>فيه لاعب ثاني (يد ثانية موصولة)؟ لو لا، اليد 1 للكمبيوتر.</summary>
        public bool SecondPlayerPresent => Gamepad.all.Count > 1 || (SplitKeyboard && Gamepad.all.Count > 0);

        public FrameInput Read()
        {
            var frame = new FrameInput();
            var pads = Gamepad.all;
            ReportDeviceChanges(pads.Count);

            PlayerInput p0 = ReadKeyboard(Keyboard.current);
            bool split = SplitKeyboard && pads.Count == 1;
            if (pads.Count > 0 && !split) p0 = Combine(p0, ReadGamepad(pads[0]));
            frame[0] = p0;
            if (pads.Count > 1) frame[1] = ReadGamepad(pads[1]);
            else if (split) frame[1] = ReadGamepad(pads[0]);
            return frame;
        }

        /// <summary>
        /// زر تبديل الكاميرا: C في الكيبورد، أو زر View/Share في أي يد. ينقرأ مرة كل إطار عرض.
        /// مو جزء من FrameInput لأنه ما يأثر على المباراة (كل لاعب يختار كاميرته).
        /// </summary>
        public bool CameraCyclePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.cKey.wasPressedThisFrame) return true;
            foreach (var pad in Gamepad.all)
                if (pad.selectButton.wasPressedThisFrame) return true;
            return false;
        }

        /// <summary>زر الإيقاف: Esc في الكيبورد، أو Start/Options/Menu في أي يد.</summary>
        public bool PausePressed()
        {
            var kb = Keyboard.current;
            // P كمان: في ملء الشاشة المتصفح ياخذ Esc لنفسه
            if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)) return true;
            foreach (var pad in Gamepad.all)
                if (pad.startButton.wasPressedThisFrame) return true;
            return false;
        }

        private static PlayerInput ReadGamepad(Gamepad pad)
        {
            // العصي فيها منطقة ميتة افتراضية من النظام، فاللمسة الخفيفة ما تحرك اللاعب
            Vector2 move = pad.leftStick.ReadValue();
            Vector2 aim = pad.rightStick.ReadValue();
            var buttons = InputButtons.None;
            if (pad.buttonSouth.isPressed) buttons |= InputButtons.Pass;
            if (pad.buttonWest.isPressed) buttons |= InputButtons.Shoot;
            if (pad.buttonEast.isPressed) buttons |= InputButtons.Deke;
            if (pad.buttonNorth.isPressed) buttons |= InputButtons.Protect;
            if (pad.rightTrigger.isPressed) buttons |= InputButtons.Turbo;
            if (pad.leftTrigger.isPressed) buttons |= InputButtons.Power;
            return new PlayerInput(ToAxis(move.x), ToAxis(move.y), ToAxis(aim.x), ToAxis(aim.y), buttons);
        }

        private static PlayerInput ReadKeyboard(Keyboard kb)
        {
            if (kb == null) return PlayerInput.Neutral;
            int moveX = Axis(kb.dKey.isPressed, kb.aKey.isPressed);
            int moveY = Axis(kb.wKey.isPressed, kb.sKey.isPressed);
            int aimX = Axis(kb.rightArrowKey.isPressed, kb.leftArrowKey.isPressed);
            int aimY = Axis(kb.upArrowKey.isPressed, kb.downArrowKey.isPressed);
            var buttons = InputButtons.None;
            if (kb.jKey.isPressed) buttons |= InputButtons.Pass;
            if (kb.kKey.isPressed) buttons |= InputButtons.Shoot;
            if (kb.lKey.isPressed) buttons |= InputButtons.Deke;
            if (kb.iKey.isPressed) buttons |= InputButtons.Protect;
            if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) buttons |= InputButtons.Turbo;
            if (kb.spaceKey.isPressed) buttons |= InputButtons.Power;
            return new PlayerInput((sbyte)moveX, (sbyte)moveY, (sbyte)aimX, (sbyte)aimY, buttons);
        }

        /// <summary>كيبورد + يد على نفس اللاعب: الأزرار تنجمع، والعصا الأقوى تفوز.</summary>
        public static PlayerInput Combine(PlayerInput a, PlayerInput b)
        {
            bool useB = b.MoveX * b.MoveX + b.MoveY * b.MoveY > a.MoveX * a.MoveX + a.MoveY * a.MoveY;
            bool aimB = b.SwitchX * b.SwitchX + b.SwitchY * b.SwitchY > a.SwitchX * a.SwitchX + a.SwitchY * a.SwitchY;
            return new PlayerInput(
                useB ? b.MoveX : a.MoveX, useB ? b.MoveY : a.MoveY,
                aimB ? b.SwitchX : a.SwitchX, aimB ? b.SwitchY : a.SwitchY,
                a.Buttons | b.Buttons);
        }

        private static int Axis(bool positive, bool negative) =>
            (positive ? PlayerInput.AxisMax : 0) - (negative ? PlayerInput.AxisMax : 0);

        private static sbyte ToAxis(float v) =>
            (sbyte)Mathf.Clamp(Mathf.RoundToInt(v * PlayerInput.AxisMax), -PlayerInput.AxisMax, PlayerInput.AxisMax);

        /// <summary>يسجل في السجل كل ما تغير عدد الأيادي (المتصفح ما يكشف اليد إلا بعد أول ضغطة زر).</summary>
        private void ReportDeviceChanges(int padCount)
        {
            if (padCount == _lastPadCount) return;
            _lastPadCount = padCount;
            Debug.Log($"LocalInputReader: keyboard={(Keyboard.current != null)}, gamepads={padCount}");
        }
    }
}
