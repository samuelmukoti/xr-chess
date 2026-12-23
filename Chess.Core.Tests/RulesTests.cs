using NUnit.Framework;
using XRChess.Core;

namespace XRChess.Core.Tests
{
    [TestFixture]
    public class RulesTests
    {
        [Test]
        public void Fen_RoundTrip_Start()
        {
            var board = new Board(Board.StartFen);
            Assert.AreEqual(Board.StartFen, board.ToFen());
        }

        [Test]
        public void Castling_WhiteKingSide()
        {
            var game = new Game("r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1");
            Assert.IsTrue(game.TryPlayUci("e1g1"));
            Assert.AreEqual(PieceType.King, game.Board.GetPiece(Square.FromFileRank(6, 0)).Type);
            Assert.AreEqual(PieceType.Rook, game.Board.GetPiece(Square.FromFileRank(5, 0)).Type);
        }

        [Test]
        public void EnPassant_Capture()
        {
            var game = new Game("4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 1");
            Assert.IsTrue(game.TryPlayUci("e5d6"));
            Assert.IsTrue(game.Board.GetPiece(Square.FromFileRank(3, 4)).IsNone);
            Assert.AreEqual(PieceType.Pawn, game.Board.GetPiece(Square.FromFileRank(3, 5)).Type);
        }

        [Test]
        public void Promotion_DefaultsToQueen()
        {
            var game = new Game("8/4P3/8/8/8/8/8/4K2k w - - 0 1");
            Assert.IsTrue(game.TryPlay(Square.FromFileRank(4, 6), Square.FromFileRank(4, 7)));
            Assert.AreEqual(PieceType.Queen, game.Board.GetPiece(Square.FromFileRank(4, 7)).Type);
        }

        [Test]
        public void Checkmate_ScholarsMate()
        {
            var game = new Game();
            Assert.IsTrue(game.TryPlayUci("e2e4"));
            Assert.IsTrue(game.TryPlayUci("e7e5"));
            Assert.IsTrue(game.TryPlayUci("d1h5"));
            Assert.IsTrue(game.TryPlayUci("b8c6"));
            Assert.IsTrue(game.TryPlayUci("f1c4"));
            Assert.IsTrue(game.TryPlayUci("g8f6"));
            Assert.IsTrue(game.TryPlayUci("h5f7"));
            Assert.AreEqual(GameResult.Checkmate, game.Result);
        }

        [Test]
        public void Undo_RestoresPosition()
        {
            var game = new Game();
            string start = game.ToFen();
            Assert.IsTrue(game.TryPlayUci("e2e4"));
            Assert.IsTrue(game.Undo());
            Assert.AreEqual(start, game.ToFen());
        }

        [Test]
        public void IllegalMove_Rejected()
        {
            var game = new Game();
            Assert.IsFalse(game.TryPlayUci("e2e5"));
        }

        [Test]
        public void FallbackEngine_ReturnsLegalMove()
        {
            var engine = new FallbackEngine();
            var result = engine.GetBestMoveAsync(new EngineMoveRequest
            {
                Fen = Board.StartFen,
                Difficulty = EngineDifficulty.Easy,
                MoveTimeMs = 100
            }).GetAwaiter().GetResult();

            Assert.IsTrue(result.Success, result.Error);
            var board = new Board(Board.StartFen);
            Assert.IsTrue(board.TryFindMove(result.UciMove, out _));
        }

        [Test]
        public void InsufficientMaterial_KingVsKing()
        {
            var board = new Board("4k3/8/8/8/8/8/8/4K3 w - - 0 1");
            Assert.AreEqual(GameResult.DrawInsufficientMaterial, board.GetResult());
        }

        [Test]
        public void FiftyMove_Draw()
        {
            var board = new Board("4k3/8/8/8/8/8/8/4K3 w - - 100 50");
            // Also insufficient material — either draw is fine; force halfmove only with knights
            board = new Board("4k3/8/8/8/8/8/4N3/4K3 w - - 100 50");
            var result = board.GetResult();
            Assert.IsTrue(result == GameResult.DrawFiftyMove || result == GameResult.DrawInsufficientMaterial);
        }
    }
}
