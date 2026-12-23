using System;
using System.Collections.Generic;
using System.Text;

namespace XRChess.Core
{
    /// <summary>
    /// Mutable chess position with make/unmake. No UnityEngine dependency.
    /// </summary>
    public sealed class Board
    {
        public const string StartFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";
        public const string KiwipeteFen =
            "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1";

        static readonly int[] KnightDeltas = { -17, -15, -10, -6, 6, 10, 15, 17 };
        static readonly int[] KingDeltas = { -9, -8, -7, -1, 1, 7, 8, 9 };
        static readonly int[] BishopDirs = { -9, -7, 7, 9 };
        static readonly int[] RookDirs = { -8, -1, 1, 8 };

        readonly Piece[] _squares = new Piece[64];
        readonly Stack<UndoInfo> _history = new Stack<UndoInfo>(256);
        readonly List<string> _positionKeys = new List<string>(128);

        public PieceColor SideToMove { get; private set; }
        public CastlingRights Castling { get; private set; }
        public int EnPassantSquare { get; private set; } = Square.None;
        public int HalfmoveClock { get; private set; }
        public int FullmoveNumber { get; private set; } = 1;
        public int WhiteKingSquare { get; private set; }
        public int BlackKingSquare { get; private set; }

        struct UndoInfo
        {
            public Move Move;
            public CastlingRights Castling;
            public int EnPassant;
            public int Halfmove;
            public Piece Captured;
            public string PositionKey;
        }

        public Board()
        {
            LoadFen(StartFen);
        }

        public Board(string fen)
        {
            LoadFen(fen);
        }

        public Piece GetPiece(int sq) => _squares[sq];

        public void Clear()
        {
            Array.Clear(_squares, 0, 64);
            SideToMove = PieceColor.White;
            Castling = CastlingRights.None;
            EnPassantSquare = Square.None;
            HalfmoveClock = 0;
            FullmoveNumber = 1;
            WhiteKingSquare = Square.None;
            BlackKingSquare = Square.None;
            _history.Clear();
            _positionKeys.Clear();
        }

        public void LoadFen(string fen)
        {
            if (string.IsNullOrWhiteSpace(fen))
                throw new ArgumentException("FEN is empty.", nameof(fen));

            Clear();
            string[] parts = fen.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 4)
                throw new ArgumentException("Invalid FEN: expected at least 4 fields.", nameof(fen));

            string[] ranks = parts[0].Split('/');
            if (ranks.Length != 8)
                throw new ArgumentException("Invalid FEN board.", nameof(fen));

            for (int rank = 7; rank >= 0; rank--)
            {
                int file = 0;
                foreach (char c in ranks[7 - rank])
                {
                    if (char.IsDigit(c))
                    {
                        file += c - '0';
                        continue;
                    }
                    if (!Piece.TryParseFen(c, out Piece piece) || file > 7)
                        throw new ArgumentException($"Invalid FEN piece '{c}'.", nameof(fen));
                    int sq = Square.FromFileRank(file, rank);
                    _squares[sq] = piece;
                    if (piece.Type == PieceType.King)
                    {
                        if (piece.IsWhite) WhiteKingSquare = sq;
                        else BlackKingSquare = sq;
                    }
                    file++;
                }
                if (file != 8)
                    throw new ArgumentException("Invalid FEN rank length.", nameof(fen));
            }

            SideToMove = parts[1] == "b" ? PieceColor.Black : PieceColor.White;

            Castling = CastlingRights.None;
            if (parts[2] != "-")
            {
                foreach (char c in parts[2])
                {
                    switch (c)
                    {
                        case 'K': Castling |= CastlingRights.WhiteKingSide; break;
                        case 'Q': Castling |= CastlingRights.WhiteQueenSide; break;
                        case 'k': Castling |= CastlingRights.BlackKingSide; break;
                        case 'q': Castling |= CastlingRights.BlackQueenSide; break;
                    }
                }
            }

            EnPassantSquare = parts[3] == "-" ? Square.None :
                Square.TryParse(parts[3], out int ep) ? ep : Square.None;

            HalfmoveClock = parts.Length > 4 && int.TryParse(parts[4], out int hm) ? hm : 0;
            FullmoveNumber = parts.Length > 5 && int.TryParse(parts[5], out int fm) ? Math.Max(1, fm) : 1;

            _positionKeys.Add(ComputeRepetitionKey());
        }

        public string ToFen()
        {
            var sb = new StringBuilder(72);
            for (int rank = 7; rank >= 0; rank--)
            {
                int empty = 0;
                for (int file = 0; file < 8; file++)
                {
                    Piece p = _squares[Square.FromFileRank(file, rank)];
                    if (p.IsNone)
                    {
                        empty++;
                    }
                    else
                    {
                        if (empty > 0) { sb.Append(empty); empty = 0; }
                        sb.Append(p.ToFenChar());
                    }
                }
                if (empty > 0) sb.Append(empty);
                if (rank > 0) sb.Append('/');
            }

            sb.Append(SideToMove == PieceColor.White ? " w " : " b ");

            if (Castling == CastlingRights.None)
            {
                sb.Append('-');
            }
            else
            {
                if ((Castling & CastlingRights.WhiteKingSide) != 0) sb.Append('K');
                if ((Castling & CastlingRights.WhiteQueenSide) != 0) sb.Append('Q');
                if ((Castling & CastlingRights.BlackKingSide) != 0) sb.Append('k');
                if ((Castling & CastlingRights.BlackQueenSide) != 0) sb.Append('q');
            }

            sb.Append(' ');
            sb.Append(EnPassantSquare == Square.None ? "-" : Square.ToAlgebraic(EnPassantSquare));
            sb.Append(' ');
            sb.Append(HalfmoveClock);
            sb.Append(' ');
            sb.Append(FullmoveNumber);
            return sb.ToString();
        }

        public Board Clone()
        {
            var copy = new Board();
            copy.LoadFen(ToFen());
            return copy;
        }

        public bool IsInCheck(PieceColor color)
        {
            int king = color == PieceColor.White ? WhiteKingSquare : BlackKingSquare;
            return IsSquareAttacked(king, Opposite(color));
        }

        public bool IsSquareAttacked(int sq, PieceColor byColor)
        {
            // Pawns
            int dir = byColor == PieceColor.White ? 1 : -1;
            int left = Square.Offset(sq, -1, -dir);
            int right = Square.Offset(sq, 1, -dir);
            if (left != Square.None)
            {
                Piece p = _squares[left];
                if (p.Color == byColor && p.Type == PieceType.Pawn) return true;
            }
            if (right != Square.None)
            {
                Piece p = _squares[right];
                if (p.Color == byColor && p.Type == PieceType.Pawn) return true;
            }

            // Knights
            foreach (int d in KnightDeltas)
            {
                int t = sq + d;
                if (!Square.IsValid(t)) continue;
                if (Math.Abs(Square.File(t) - Square.File(sq)) > 2) continue;
                Piece p = _squares[t];
                if (p.Color == byColor && p.Type == PieceType.Knight) return true;
            }

            // King
            foreach (int d in KingDeltas)
            {
                int t = sq + d;
                if (!Square.IsValid(t)) continue;
                if (Math.Abs(Square.File(t) - Square.File(sq)) > 1) continue;
                Piece p = _squares[t];
                if (p.Color == byColor && p.Type == PieceType.King) return true;
            }

            if (IsAttackedBySlider(sq, byColor, BishopDirs, PieceType.Bishop, PieceType.Queen)) return true;
            if (IsAttackedBySlider(sq, byColor, RookDirs, PieceType.Rook, PieceType.Queen)) return true;
            return false;
        }

        bool IsAttackedBySlider(int sq, PieceColor byColor, int[] dirs, PieceType slider, PieceType queen)
        {
            foreach (int dir in dirs)
            {
                int t = sq;
                while (true)
                {
                    int prevFile = Square.File(t);
                    t += dir;
                    if (!Square.IsValid(t)) break;
                    if (Math.Abs(Square.File(t) - prevFile) > 1) break;
                    Piece p = _squares[t];
                    if (!p.IsNone)
                    {
                        if (p.Color == byColor && (p.Type == slider || p.Type == queen))
                            return true;
                        break;
                    }
                }
            }
            return false;
        }

        public List<Move> GenerateLegalMoves()
        {
            var pseudo = new List<Move>(64);
            GeneratePseudoLegalMoves(pseudo);
            var legal = new List<Move>(pseudo.Count);
            foreach (Move m in pseudo)
            {
                MakeMove(m);
                bool stillInCheck = IsInCheck(Opposite(SideToMove));
                UnmakeMove();
                if (!stillInCheck)
                    legal.Add(m);
            }
            return legal;
        }

        public List<Move> GenerateLegalMovesFrom(int from)
        {
            var all = GenerateLegalMoves();
            var filtered = new List<Move>();
            foreach (Move m in all)
            {
                if (m.From == from) filtered.Add(m);
            }
            return filtered;
        }

        public bool TryFindMove(string uci, out Move move)
        {
            move = Move.Null;
            if (string.IsNullOrEmpty(uci) || uci.Length < 4) return false;
            if (!Square.TryParse(uci.Substring(0, 2), out int from)) return false;
            if (!Square.TryParse(uci.Substring(2, 2), out int to)) return false;
            PieceType promo = PieceType.None;
            if (uci.Length >= 5)
            {
                switch (char.ToLowerInvariant(uci[4]))
                {
                    case 'q': promo = PieceType.Queen; break;
                    case 'r': promo = PieceType.Rook; break;
                    case 'b': promo = PieceType.Bishop; break;
                    case 'n': promo = PieceType.Knight; break;
                }
            }

            foreach (Move m in GenerateLegalMoves())
            {
                if (m.From == from && m.To == to)
                {
                    if (m.IsPromotion)
                    {
                        if (promo == PieceType.None) promo = PieceType.Queen;
                        if (m.Promotion == promo)
                        {
                            move = m;
                            return true;
                        }
                    }
                    else
                    {
                        move = m;
                        return true;
                    }
                }
            }
            return false;
        }

        public bool TryMakeUci(string uci)
        {
            if (!TryFindMove(uci, out Move move)) return false;
            MakeMove(move);
            return true;
        }

        public void MakeMove(Move move)
        {
            var undo = new UndoInfo
            {
                Move = move,
                Castling = Castling,
                EnPassant = EnPassantSquare,
                Halfmove = HalfmoveClock,
                Captured = Piece.Empty,
                PositionKey = _positionKeys.Count > 0 ? _positionKeys[_positionKeys.Count - 1] : null
            };

            Piece moving = _squares[move.From];
            Piece captured = _squares[move.To];
            undo.Captured = captured;

            _squares[move.From] = Piece.Empty;
            EnPassantSquare = Square.None;

            bool isPawn = moving.Type == PieceType.Pawn;
            if (isPawn || captured.Type != PieceType.None)
                HalfmoveClock = 0;
            else
                HalfmoveClock++;

            if ((move.Flags & MoveFlags.EnPassant) != 0)
            {
                int capSq = Square.FromFileRank(Square.File(move.To), Square.Rank(move.From));
                undo.Captured = _squares[capSq];
                _squares[capSq] = Piece.Empty;
            }
            else if ((move.Flags & MoveFlags.Capture) != 0)
            {
                // already captured via overwrite
            }

            if ((move.Flags & MoveFlags.CastleKingSide) != 0)
            {
                if (moving.IsWhite)
                {
                    _squares[Square.FromFileRank(5, 0)] = _squares[Square.FromFileRank(7, 0)];
                    _squares[Square.FromFileRank(7, 0)] = Piece.Empty;
                }
                else
                {
                    _squares[Square.FromFileRank(5, 7)] = _squares[Square.FromFileRank(7, 7)];
                    _squares[Square.FromFileRank(7, 7)] = Piece.Empty;
                }
            }
            else if ((move.Flags & MoveFlags.CastleQueenSide) != 0)
            {
                if (moving.IsWhite)
                {
                    _squares[Square.FromFileRank(3, 0)] = _squares[Square.FromFileRank(0, 0)];
                    _squares[Square.FromFileRank(0, 0)] = Piece.Empty;
                }
                else
                {
                    _squares[Square.FromFileRank(3, 7)] = _squares[Square.FromFileRank(0, 7)];
                    _squares[Square.FromFileRank(0, 7)] = Piece.Empty;
                }
            }

            if ((move.Flags & MoveFlags.Promotion) != 0)
            {
                _squares[move.To] = Piece.Create(moving.Color, move.Promotion);
            }
            else
            {
                _squares[move.To] = moving;
            }

            if (moving.Type == PieceType.King)
            {
                if (moving.IsWhite) WhiteKingSquare = move.To;
                else BlackKingSquare = move.To;
                if (moving.IsWhite)
                    Castling &= ~(CastlingRights.WhiteKingSide | CastlingRights.WhiteQueenSide);
                else
                    Castling &= ~(CastlingRights.BlackKingSide | CastlingRights.BlackQueenSide);
            }

            UpdateCastlingRights(move.From, move.To, moving, undo.Captured);

            if ((move.Flags & MoveFlags.DoublePawnPush) != 0)
            {
                EnPassantSquare = Square.FromFileRank(Square.File(move.From),
                    (Square.Rank(move.From) + Square.Rank(move.To)) / 2);
            }

            if (SideToMove == PieceColor.Black)
                FullmoveNumber++;

            SideToMove = Opposite(SideToMove);
            _history.Push(undo);
            _positionKeys.Add(ComputeRepetitionKey());
        }

        public void UnmakeMove()
        {
            if (_history.Count == 0) return;
            UndoInfo undo = _history.Pop();
            if (_positionKeys.Count > 0)
                _positionKeys.RemoveAt(_positionKeys.Count - 1);

            Move move = undo.Move;
            SideToMove = Opposite(SideToMove);
            if (SideToMove == PieceColor.Black)
                FullmoveNumber--;

            Castling = undo.Castling;
            EnPassantSquare = undo.EnPassant;
            HalfmoveClock = undo.Halfmove;

            Piece moving = (move.Flags & MoveFlags.Promotion) != 0
                ? Piece.Create(SideToMove, PieceType.Pawn)
                : _squares[move.To];

            if ((move.Flags & MoveFlags.Promotion) != 0)
                moving = Piece.Create(SideToMove, PieceType.Pawn);

            _squares[move.From] = Piece.Create(SideToMove, move.MovingType);

            if ((move.Flags & MoveFlags.EnPassant) != 0)
            {
                _squares[move.To] = Piece.Empty;
                int capSq = Square.FromFileRank(Square.File(move.To), Square.Rank(move.From));
                _squares[capSq] = undo.Captured;
            }
            else
            {
                _squares[move.To] = undo.Captured;
            }

            if ((move.Flags & MoveFlags.CastleKingSide) != 0)
            {
                if (SideToMove == PieceColor.White)
                {
                    _squares[Square.FromFileRank(7, 0)] = _squares[Square.FromFileRank(5, 0)];
                    _squares[Square.FromFileRank(5, 0)] = Piece.Empty;
                }
                else
                {
                    _squares[Square.FromFileRank(7, 7)] = _squares[Square.FromFileRank(5, 7)];
                    _squares[Square.FromFileRank(5, 7)] = Piece.Empty;
                }
            }
            else if ((move.Flags & MoveFlags.CastleQueenSide) != 0)
            {
                if (SideToMove == PieceColor.White)
                {
                    _squares[Square.FromFileRank(0, 0)] = _squares[Square.FromFileRank(3, 0)];
                    _squares[Square.FromFileRank(3, 0)] = Piece.Empty;
                }
                else
                {
                    _squares[Square.FromFileRank(0, 7)] = _squares[Square.FromFileRank(3, 7)];
                    _squares[Square.FromFileRank(3, 7)] = Piece.Empty;
                }
            }

            if (move.MovingType == PieceType.King)
            {
                if (SideToMove == PieceColor.White) WhiteKingSquare = move.From;
                else BlackKingSquare = move.From;
            }
        }

        void UpdateCastlingRights(int from, int to, Piece moving, Piece captured)
        {
            if (from == 0 || to == 0) Castling &= ~CastlingRights.WhiteQueenSide;
            if (from == 7 || to == 7) Castling &= ~CastlingRights.WhiteKingSide;
            if (from == 56 || to == 56) Castling &= ~CastlingRights.BlackQueenSide;
            if (from == 63 || to == 63) Castling &= ~CastlingRights.BlackKingSide;

            if (moving.Type == PieceType.Rook)
            {
                if (from == 0) Castling &= ~CastlingRights.WhiteQueenSide;
                if (from == 7) Castling &= ~CastlingRights.WhiteKingSide;
                if (from == 56) Castling &= ~CastlingRights.BlackQueenSide;
                if (from == 63) Castling &= ~CastlingRights.BlackKingSide;
            }
        }

        void GeneratePseudoLegalMoves(List<Move> moves)
        {
            for (int sq = 0; sq < 64; sq++)
            {
                Piece p = _squares[sq];
                if (p.IsNone || p.Color != SideToMove) continue;
                switch (p.Type)
                {
                    case PieceType.Pawn: GeneratePawnMoves(sq, p, moves); break;
                    case PieceType.Knight: GenerateKnightMoves(sq, p, moves); break;
                    case PieceType.Bishop: GenerateSliderMoves(sq, p, BishopDirs, moves); break;
                    case PieceType.Rook: GenerateSliderMoves(sq, p, RookDirs, moves); break;
                    case PieceType.Queen:
                        GenerateSliderMoves(sq, p, BishopDirs, moves);
                        GenerateSliderMoves(sq, p, RookDirs, moves);
                        break;
                    case PieceType.King: GenerateKingMoves(sq, p, moves); break;
                }
            }
        }

        void GeneratePawnMoves(int sq, Piece pawn, List<Move> moves)
        {
            int dir = pawn.IsWhite ? 1 : -1;
            int startRank = pawn.IsWhite ? 1 : 6;
            int promoRank = pawn.IsWhite ? 7 : 0;

            int one = Square.Offset(sq, 0, dir);
            if (one != Square.None && _squares[one].IsNone)
            {
                if (Square.Rank(one) == promoRank)
                    AddPromotions(sq, one, pawn.Type, PieceType.None, MoveFlags.Promotion, moves);
                else
                    moves.Add(new Move(sq, one, pawn.Type));

                if (Square.Rank(sq) == startRank)
                {
                    int two = Square.Offset(sq, 0, dir * 2);
                    if (two != Square.None && _squares[two].IsNone)
                        moves.Add(new Move(sq, two, pawn.Type, PieceType.None, MoveFlags.DoublePawnPush));
                }
            }

            foreach (int df in new[] { -1, 1 })
            {
                int cap = Square.Offset(sq, df, dir);
                if (cap == Square.None) continue;
                Piece target = _squares[cap];
                if (!target.IsNone && target.Color != pawn.Color)
                {
                    if (Square.Rank(cap) == promoRank)
                        AddPromotions(sq, cap, pawn.Type, target.Type,
                            MoveFlags.Capture | MoveFlags.Promotion, moves);
                    else
                        moves.Add(new Move(sq, cap, pawn.Type, target.Type, MoveFlags.Capture));
                }
                else if (cap == EnPassantSquare)
                {
                    moves.Add(new Move(sq, cap, pawn.Type, PieceType.Pawn,
                        MoveFlags.Capture | MoveFlags.EnPassant));
                }
            }
        }

        static void AddPromotions(int from, int to, PieceType moving, PieceType captured,
            MoveFlags flags, List<Move> moves)
        {
            foreach (PieceType promo in new[]
                     { PieceType.Queen, PieceType.Rook, PieceType.Bishop, PieceType.Knight })
            {
                moves.Add(new Move(from, to, moving, captured, flags, promo));
            }
        }

        void GenerateKnightMoves(int sq, Piece piece, List<Move> moves)
        {
            foreach (int d in KnightDeltas)
            {
                int t = sq + d;
                if (!Square.IsValid(t)) continue;
                if (Math.Abs(Square.File(t) - Square.File(sq)) > 2) continue;
                Piece target = _squares[t];
                if (target.IsNone)
                    moves.Add(new Move(sq, t, piece.Type));
                else if (target.Color != piece.Color)
                    moves.Add(new Move(sq, t, piece.Type, target.Type, MoveFlags.Capture));
            }
        }

        void GenerateSliderMoves(int sq, Piece piece, int[] dirs, List<Move> moves)
        {
            foreach (int dir in dirs)
            {
                int t = sq;
                while (true)
                {
                    int prevFile = Square.File(t);
                    t += dir;
                    if (!Square.IsValid(t)) break;
                    if (Math.Abs(Square.File(t) - prevFile) > 1) break;
                    Piece target = _squares[t];
                    if (target.IsNone)
                    {
                        moves.Add(new Move(sq, t, piece.Type));
                    }
                    else
                    {
                        if (target.Color != piece.Color)
                            moves.Add(new Move(sq, t, piece.Type, target.Type, MoveFlags.Capture));
                        break;
                    }
                }
            }
        }

        void GenerateKingMoves(int sq, Piece piece, List<Move> moves)
        {
            foreach (int d in KingDeltas)
            {
                int t = sq + d;
                if (!Square.IsValid(t)) continue;
                if (Math.Abs(Square.File(t) - Square.File(sq)) > 1) continue;
                Piece target = _squares[t];
                if (target.IsNone)
                    moves.Add(new Move(sq, t, piece.Type));
                else if (target.Color != piece.Color)
                    moves.Add(new Move(sq, t, piece.Type, target.Type, MoveFlags.Capture));
            }

            if (IsInCheck(piece.Color)) return;

            if (piece.IsWhite)
            {
                if ((Castling & CastlingRights.WhiteKingSide) != 0)
                    TryAddCastle(sq, 6, 5, 7, MoveFlags.CastleKingSide, piece, moves);
                if ((Castling & CastlingRights.WhiteQueenSide) != 0)
                    TryAddCastle(sq, 2, 3, 0, MoveFlags.CastleQueenSide, piece, moves, clearExtra: 1);
            }
            else
            {
                if ((Castling & CastlingRights.BlackKingSide) != 0)
                    TryAddCastle(sq, 62, 61, 63, MoveFlags.CastleKingSide, piece, moves);
                if ((Castling & CastlingRights.BlackQueenSide) != 0)
                    TryAddCastle(sq, 58, 59, 56, MoveFlags.CastleQueenSide, piece, moves, clearExtra: 57);
            }
        }

        void TryAddCastle(int kingFrom, int kingTo, int through, int rookFrom, MoveFlags flag,
            Piece piece, List<Move> moves, int clearExtra = -1)
        {
            if (!_squares[kingTo].IsNone || !_squares[through].IsNone) return;
            if (clearExtra >= 0 && !_squares[clearExtra].IsNone) return;
            PieceColor enemy = Opposite(piece.Color);
            if (IsSquareAttacked(through, enemy) || IsSquareAttacked(kingTo, enemy)) return;
            moves.Add(new Move(kingFrom, kingTo, piece.Type, PieceType.None, flag));
        }

        public GameResult GetResult()
        {
            if (HalfmoveClock >= 100) return GameResult.DrawFiftyMove;
            if (IsInsufficientMaterial()) return GameResult.DrawInsufficientMaterial;
            if (GetRepetitionCount() >= 3) return GameResult.DrawThreefold;

            var legal = GenerateLegalMoves();
            if (legal.Count == 0)
                return IsInCheck(SideToMove) ? GameResult.Checkmate : GameResult.Stalemate;
            return GameResult.Ongoing;
        }

        public bool IsInsufficientMaterial()
        {
            int whiteMinors = 0, blackMinors = 0;
            bool whiteBishop = false, blackBishop = false;
            int whiteBishopColor = -1, blackBishopColor = -1;
            bool hasMajorOrPawn = false;

            for (int sq = 0; sq < 64; sq++)
            {
                Piece p = _squares[sq];
                if (p.IsNone || p.Type == PieceType.King) continue;
                if (p.Type == PieceType.Pawn || p.Type == PieceType.Rook || p.Type == PieceType.Queen)
                {
                    hasMajorOrPawn = true;
                    break;
                }
                if (p.Type == PieceType.Knight)
                {
                    if (p.IsWhite) whiteMinors++;
                    else blackMinors++;
                }
                else if (p.Type == PieceType.Bishop)
                {
                    int color = (Square.File(sq) + Square.Rank(sq)) & 1;
                    if (p.IsWhite)
                    {
                        whiteMinors++;
                        whiteBishop = true;
                        whiteBishopColor = color;
                    }
                    else
                    {
                        blackMinors++;
                        blackBishop = true;
                        blackBishopColor = color;
                    }
                }
            }

            if (hasMajorOrPawn) return false;
            if (whiteMinors == 0 && blackMinors == 0) return true; // K vs K
            if (whiteMinors + blackMinors == 1) return true; // K+N or K+B vs K
            if (whiteMinors == 1 && blackMinors == 1 && whiteBishop && blackBishop &&
                whiteBishopColor == blackBishopColor)
                return true; // bishops of same color
            return false;
        }

        int GetRepetitionCount()
        {
            if (_positionKeys.Count == 0) return 1;
            string key = _positionKeys[_positionKeys.Count - 1];
            int count = 0;
            foreach (string k in _positionKeys)
            {
                if (k == key) count++;
            }
            return count;
        }

        string ComputeRepetitionKey()
        {
            // FEN without halfmove/fullmove — standard threefold key
            string fen = ToFen();
            string[] parts = fen.Split(' ');
            return $"{parts[0]} {parts[1]} {parts[2]} {parts[3]}";
        }

        public static PieceColor Opposite(PieceColor c) =>
            c == PieceColor.White ? PieceColor.Black : PieceColor.White;

        public long Perft(int depth)
        {
            if (depth == 0) return 1;
            var moves = GenerateLegalMoves();
            if (depth == 1) return moves.Count;
            long nodes = 0;
            foreach (Move m in moves)
            {
                MakeMove(m);
                nodes += Perft(depth - 1);
                UnmakeMove();
            }
            return nodes;
        }
    }
}
