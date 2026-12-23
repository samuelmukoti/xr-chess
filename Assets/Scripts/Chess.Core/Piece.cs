namespace XRChess.Core
{
    public enum PieceColor : byte
    {
        White = 0,
        Black = 1,
        None = 2
    }

    public enum PieceType : byte
    {
        None = 0,
        Pawn = 1,
        Knight = 2,
        Bishop = 3,
        Rook = 4,
        Queen = 5,
        King = 6
    }

    public readonly struct Piece : System.IEquatable<Piece>
    {
        public readonly PieceColor Color;
        public readonly PieceType Type;

        public Piece(PieceColor color, PieceType type)
        {
            Color = color;
            Type = type;
        }

        public bool IsNone => Type == PieceType.None;
        public bool IsWhite => Color == PieceColor.White;
        public bool IsBlack => Color == PieceColor.Black;

        public static Piece Empty => new Piece(PieceColor.None, PieceType.None);

        public static Piece Create(PieceColor color, PieceType type) => new Piece(color, type);

        public char ToFenChar()
        {
            if (IsNone) return '1';
            char c;
            switch (Type)
            {
                case PieceType.Pawn: c = 'p'; break;
                case PieceType.Knight: c = 'n'; break;
                case PieceType.Bishop: c = 'b'; break;
                case PieceType.Rook: c = 'r'; break;
                case PieceType.Queen: c = 'q'; break;
                case PieceType.King: c = 'k'; break;
                default: return '?';
            }
            return IsWhite ? char.ToUpperInvariant(c) : c;
        }

        public static bool TryParseFen(char c, out Piece piece)
        {
            PieceColor color = char.IsUpper(c) ? PieceColor.White : PieceColor.Black;
            switch (char.ToLowerInvariant(c))
            {
                case 'p': piece = new Piece(color, PieceType.Pawn); return true;
                case 'n': piece = new Piece(color, PieceType.Knight); return true;
                case 'b': piece = new Piece(color, PieceType.Bishop); return true;
                case 'r': piece = new Piece(color, PieceType.Rook); return true;
                case 'q': piece = new Piece(color, PieceType.Queen); return true;
                case 'k': piece = new Piece(color, PieceType.King); return true;
                default:
                    piece = Empty;
                    return false;
            }
        }

        public bool Equals(Piece other) => Color == other.Color && Type == other.Type;
        public override bool Equals(object obj) => obj is Piece other && Equals(other);
        public override int GetHashCode() => ((int)Color << 8) | (int)Type;
        public static bool operator ==(Piece a, Piece b) => a.Equals(b);
        public static bool operator !=(Piece a, Piece b) => !a.Equals(b);
        public override string ToString() => IsNone ? "." : ToFenChar().ToString();
    }
}
