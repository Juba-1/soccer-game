using Game.Presentation.Input;
using UnityEngine;
using Gamepad = UnityEngine.InputSystem.Gamepad;
using Keyboard = UnityEngine.InputSystem.Keyboard;

namespace Game.Presentation.Hud
{
    /// <summary>
    /// تنقل القوائم لكل لاعب على حدة، بنفس توزيع الأجهزة في المباراة (LocalInputReader):
    /// اللاعب 1 = الكيبورد + أول يد، اللاعب 2 = ثاني يد. في "فيرسس" بيد وحدة: الكيبورد للأول واليد للثاني.
    /// </summary>
    internal sealed class MenuInput
    {
        public struct Nav
        {
            public int X, Y;
            public bool Confirm, Back, Alt, Start;
            public bool Any => X != 0 || Y != 0 || Confirm || Back || Alt || Start;
        }

        private readonly float[] _cooldown = new float[2];
        private readonly bool[] _stickArmed = { true, true };
        /// <summary>كيبورد في وضع كتابة الرمز: الحروف تنكتب، فالتنقل بالأسهم بس.</summary>
        public bool TypingMode;

        public static bool Split => LocalInputReader.SplitKeyboard;

        /// <summary>اللاعب 2 عنده جهاز؟</summary>
        public static bool SecondDevice => Gamepad.all.Count > 1 || (Split && Gamepad.all.Count > 0);

        public Nav Read(int player)
        {
            var n = new Nav();
            var pads = Gamepad.all;
            if (player == 0)
            {
                ReadKeyboard(ref n, Keyboard.current);
                if (pads.Count > 0 && !(Split && pads.Count == 1)) ReadPad(ref n, pads[0], 0);
            }
            else
            {
                Gamepad pad = pads.Count > 1 ? pads[1] : (Split && pads.Count == 1 ? pads[0] : null);
                if (pad != null) ReadPad(ref n, pad, 1);
            }
            return n;
        }

        /// <summary>أي ضغطة من أي جهاز (شاشة العنوان).</summary>
        public static bool AnyPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) return true;
            foreach (var pad in Gamepad.all)
                if (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame
                    || pad.buttonNorth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame) return true;
            var p = UnityEngine.InputSystem.Pointer.current;
            return p != null && p.press.wasPressedThisFrame;
        }

        private void ReadKeyboard(ref Nav n, Keyboard kb)
        {
            if (kb == null) return;
            if (kb.upArrowKey.wasPressedThisFrame || (!TypingMode && kb.wKey.wasPressedThisFrame)) n.Y--;
            if (kb.downArrowKey.wasPressedThisFrame || (!TypingMode && kb.sKey.wasPressedThisFrame)) n.Y++;
            if (kb.leftArrowKey.wasPressedThisFrame || (!TypingMode && kb.aKey.wasPressedThisFrame)) n.X--;
            if (kb.rightArrowKey.wasPressedThisFrame || (!TypingMode && kb.dKey.wasPressedThisFrame)) n.X++;
            n.Confirm |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || (!TypingMode && (kb.spaceKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame));
            n.Back |= kb.escapeKey.wasPressedThisFrame || (!TypingMode && kb.backspaceKey.wasPressedThisFrame);
            n.Alt |= !TypingMode && (kb.iKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame);
        }

        private void ReadPad(ref Nav n, Gamepad pad, int player)
        {
            if (pad.dpad.up.wasPressedThisFrame) n.Y--;
            if (pad.dpad.down.wasPressedThisFrame) n.Y++;
            if (pad.dpad.left.wasPressedThisFrame) n.X--;
            if (pad.dpad.right.wasPressedThisFrame) n.X++;
            _cooldown[player] -= Time.unscaledDeltaTime;
            Vector2 st = pad.leftStick.ReadValue();
            if (st.magnitude < 0.3f) _stickArmed[player] = true;
            if (_stickArmed[player] && st.magnitude > 0.6f && _cooldown[player] <= 0f)
            {
                if (Mathf.Abs(st.y) > Mathf.Abs(st.x)) n.Y += st.y > 0 ? -1 : 1; else n.X += st.x > 0 ? 1 : -1;
                _cooldown[player] = 0.2f;
            }
            n.Confirm |= pad.buttonSouth.wasPressedThisFrame;
            n.Back |= pad.buttonEast.wasPressedThisFrame;
            n.Alt |= pad.buttonNorth.wasPressedThisFrame;
            n.Start |= pad.startButton.wasPressedThisFrame;
        }

        /// <summary>حروف الكيبورد المكتوبة هالإطار (للرمز)، وBackspace = -1.</summary>
        public static int TypedLetter()
        {
            var kb = Keyboard.current;
            if (kb == null) return 0;
            if (kb.backspaceKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame) return -1;
            for (int i = 0; i < 26; i++)
                if (kb[UnityEngine.InputSystem.Key.A + i].wasPressedThisFrame) return 'A' + i;
            return 0;
        }
    }
}
