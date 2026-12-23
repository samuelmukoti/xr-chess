using System;

namespace XRChess.Core
{
    /// <summary>0 = a1 … 63 = h8.</summary>
    public static class Square
    {
        public const int Count = 64;
        public const int None = -1;

        public static int File(int sq) => sq & 7;
        public static int Rank(int sq) => sq >> 3;
        public static int FromFileRank(int file, int rank) => rank * 8 + file;

        public static bool IsValid(int sq) => (uint)sq < Count;

        public static bool TryParse(string algebraic, out int sq)
        {
            sq = None;
            if (string.IsNullOrEmpty(algebraic) || algebraic.Length < 2) return false;
            char f = algebraic[0];
            char r = algebraic[1];
            if (f < 'a' || f > 'h' || r < '1' || r > '8') return false;
            sq = FromFileRank(f - 'a', r - '1');
            return true;
        }

        public static string ToAlgebraic(int sq)
        {
            if (!IsValid(sq)) return "-";
            return $"{(char)('a' + File(sq))}{(char)('1' + Rank(sq))}";
        }

        public static int Offset(int sq, int df, int dr)
        {
            int f = File(sq) + df;
            int r = Rank(sq) + dr;
            if (f < 0 || f > 7 || r < 0 || r > 7) return None;
            return FromFileRank(f, r);
        }
    }

    [Flags]
    public enum CastlingRights : byte
    {
        None = 0,
        WhiteKingSide = 1,
        WhiteQueenSide = 2,
        BlackKingSide = 4,
        BlackQueenSide = 8,
        All = WhiteKingSide | WhiteQueenSide | BlackKingSide | BlackQueenSide
    }

    public enum GameResult : byte
    {
        Ongoing = 0,
        Checkmate = 1,
        Stalemate = 2,
        DrawFiftyMove = 3,
        DrawThreefold = 4,
        DrawInsufficientMaterial = 5
    }
}
