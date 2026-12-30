using System;
using GorillaComputer.Models;

namespace GorillaComputer.RealCI
{
    public enum EKeyboardKey
    {
        NUM0,
        NUM1,
        NUM2,
        NUM3,
        NUM4,
        NUM5,
        NUM6,
        NUM7,
        NUM8,
        NUM9,
        A, B, C, D, E, F, G, H, I, J, K, L, M,
        N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
        Delete,
        Enter,
        Back,
        Option1,
        Option2,
        Option3,
        Up,
        Down,
        Left,
        Right
    }

    public static class KeyExtension
    {
        public static bool TryParseNumber(this EKeyboardKey key, out int number)
        {
            number = 0;
            if (key >= EKeyboardKey.NUM0 && key <= EKeyboardKey.NUM9)
            {
                number = (int)(key - EKeyboardKey.NUM0);
                return true;
            }
            return false;
        }

        public static bool IsFunctionKey(this EKeyboardKey key)
        {
            return key switch
            {
                EKeyboardKey.Delete or EKeyboardKey.Enter or EKeyboardKey.Back or
                EKeyboardKey.Option1 or EKeyboardKey.Option2 or EKeyboardKey.Option3 or
                EKeyboardKey.Up or EKeyboardKey.Down or EKeyboardKey.Left or EKeyboardKey.Right => true,
                _ => false,
            };
        }

        public static EKeyboardKey FromKeyBinding(KeyBinding binding)
        {
            return binding switch
            {
                KeyBinding.zero => EKeyboardKey.NUM0,
                KeyBinding.one => EKeyboardKey.NUM1,
                KeyBinding.two => EKeyboardKey.NUM2,
                KeyBinding.three => EKeyboardKey.NUM3,
                KeyBinding.four => EKeyboardKey.NUM4,
                KeyBinding.five => EKeyboardKey.NUM5,
                KeyBinding.six => EKeyboardKey.NUM6,
                KeyBinding.seven => EKeyboardKey.NUM7,
                KeyBinding.eight => EKeyboardKey.NUM8,
                KeyBinding.nine => EKeyboardKey.NUM9,
                KeyBinding.up => EKeyboardKey.Up,
                KeyBinding.down => EKeyboardKey.Down,
                KeyBinding.delete => EKeyboardKey.Delete,
                KeyBinding.enter => EKeyboardKey.Enter,
                KeyBinding.option1 => EKeyboardKey.Option1,
                KeyBinding.option2 => EKeyboardKey.Option2,
                KeyBinding.option3 => EKeyboardKey.Option3,
                KeyBinding.option4 => EKeyboardKey.Back,
                KeyBinding.A => EKeyboardKey.A,
                KeyBinding.B => EKeyboardKey.B,
                KeyBinding.C => EKeyboardKey.C,
                KeyBinding.D => EKeyboardKey.D,
                KeyBinding.E => EKeyboardKey.E,
                KeyBinding.F => EKeyboardKey.F,
                KeyBinding.G => EKeyboardKey.G,
                KeyBinding.H => EKeyboardKey.H,
                KeyBinding.I => EKeyboardKey.I,
                KeyBinding.J => EKeyboardKey.J,
                KeyBinding.K => EKeyboardKey.K,
                KeyBinding.L => EKeyboardKey.L,
                KeyBinding.M => EKeyboardKey.M,
                KeyBinding.N => EKeyboardKey.N,
                KeyBinding.O => EKeyboardKey.O,
                KeyBinding.P => EKeyboardKey.P,
                KeyBinding.Q => EKeyboardKey.Q,
                KeyBinding.R => EKeyboardKey.R,
                KeyBinding.S => EKeyboardKey.S,
                KeyBinding.T => EKeyboardKey.T,
                KeyBinding.U => EKeyboardKey.U,
                KeyBinding.V => EKeyboardKey.V,
                KeyBinding.W => EKeyboardKey.W,
                KeyBinding.X => EKeyboardKey.X,
                KeyBinding.Y => EKeyboardKey.Y,
                KeyBinding.Z => EKeyboardKey.Z,
                _ => EKeyboardKey.Back
            };
        }
    }
}
