using System;

namespace XRChess.Core
{
    [Flags]
    public enum MoveFlags : ushort
    {
        None = 0,
        Capture = 1 << 0,
        DoublePawnPush = 1 << 1,
        EnPassant = 1 << 2,
        CastleKingSide = 1 << 3,
        CastleQueenSide = 1 << 4,
        Promotion = 1 << 5
    }

    public readonly struct Move : IEquatable<Move>
    {
        public readonly int From;
        public readonly int To;
        public readonly PieceType Promotion;
        public readonly MoveFlags Flags;
        public readonly PieceType MovingType;
        public readonly PieceType CapturedType;

        public Move(int from, int to, PieceType movingType, PieceType capturedType = PieceType.None,
            MoveFlags flags = MoveFlags.None, PieceType promotion = PieceType.None)
        {
            From = from;
            To = to;
            MovingType = movingType;
            CapturedType = capturedType;
            Flags = flags;
            Promotion = promotion;
        }

        public bool IsCapture => (Flags & (MoveFlags.Capture | MoveFlags.EnPassant)) != 0;
        public bool IsPromotion => (Flags & MoveFlags.Promotion) != 0;
        public bool IsCastle => (Flags & (MoveFlags.CastleKingSide | MoveFlags.CastleQueenSide)) != 0;
        public bool IsNull => From == To && Flags == MoveFlags.None && MovingType == PieceType.None;

        public static Move Null => default;

        public string ToUci()
        {
            string s = Square.ToAlgebraic(From) + Square.ToAlgebraic(To);
            if (IsPromotion)
            {
                char p;
                switch (Promotion)
                {
                    case PieceType.Queen: p = 'q'; break;
                    case PieceType.Rook: p = 'r'; break;
                    case PieceType.Bishop: p = 'b'; break;
                    case PieceType.Knight: p = 'n'; break;
                    default: p = 'q'; break;
                }
                s += p;
            }
            return s;
        }

        public bool Equals(Move other) =>
            From == other.From && To == other.To && Promotion == other.Promotion &&
            Flags == other.Flags && MovingType == other.MovingType && CapturedType == other.CapturedType;

        public override bool Equals(object obj) => obj is Move m && Equals(m);
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = From;
                hash = (hash * 397) ^ To;
                hash = (hash * 397) ^ (int)Promotion;
                hash = (hash * 397) ^ (int)Flags;
                return hash;
            }
        }
        public static bool operator ==(Move a, Move b) => a.Equals(b);
        public static bool operator !=(Move a, Move b) => !a.Equals(b);
        public override string ToString() => ToUci();
    }
}
