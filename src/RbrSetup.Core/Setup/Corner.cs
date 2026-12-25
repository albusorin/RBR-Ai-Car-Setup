using System;

namespace RbrSetup.Core.Setup
{
    /// <summary>One of the four wheel positions.</summary>
    public enum Corner
    {
        FrontLeft,
        FrontRight,
        RearLeft,
        RearRight
    }

    public static class CornerExtensions
    {
        public static readonly Corner[] All =
            { Corner.FrontLeft, Corner.FrontRight, Corner.RearLeft, Corner.RearRight };

        /// <summary>The suffix RBR uses in block names: WheelLF, SpringDamperRB, TyreLB...</summary>
        public static string FileSuffix(this Corner corner)
        {
            switch (corner)
            {
                case Corner.FrontLeft: return "LF";
                case Corner.FrontRight: return "RF";
                case Corner.RearLeft: return "LB";
                case Corner.RearRight: return "RB";
                default: throw new ArgumentOutOfRangeException(nameof(corner));
            }
        }

        public static bool IsFront(this Corner corner) =>
            corner == Corner.FrontLeft || corner == Corner.FrontRight;

        public static bool IsLeft(this Corner corner) =>
            corner == Corner.FrontLeft || corner == Corner.RearLeft;

        /// <summary>The wheel on the other side of the same axle: FL ↔ FR, RL ↔ RR.</summary>
        public static Corner Mirror(this Corner corner)
        {
            switch (corner)
            {
                case Corner.FrontLeft: return Corner.FrontRight;
                case Corner.FrontRight: return Corner.FrontLeft;
                case Corner.RearLeft: return Corner.RearRight;
                case Corner.RearRight: return Corner.RearLeft;
                default: throw new ArgumentOutOfRangeException(nameof(corner));
            }
        }

        /// <summary>Short label for UI: "FL", "FR", "RL", "RR".</summary>
        public static string ShortName(this Corner corner)
        {
            switch (corner)
            {
                case Corner.FrontLeft: return "FL";
                case Corner.FrontRight: return "FR";
                case Corner.RearLeft: return "RL";
                case Corner.RearRight: return "RR";
                default: throw new ArgumentOutOfRangeException(nameof(corner));
            }
        }
    }
}
