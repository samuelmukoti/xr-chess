using NUnit.Framework;
using XRChess.Core;

namespace XRChess.Core.Tests
{
    [TestFixture]
    public class PerftTests
    {
        [Test]
        public void StartPosition_Depth1()
        {
            var board = new Board(Board.StartFen);
            Assert.AreEqual(20, board.Perft(1));
        }

        [Test]
        public void StartPosition_Depth2()
        {
            var board = new Board(Board.StartFen);
            Assert.AreEqual(400, board.Perft(2));
        }

        [Test]
        public void StartPosition_Depth3()
        {
            var board = new Board(Board.StartFen);
            Assert.AreEqual(8902, board.Perft(3));
        }

        [Test]
        public void StartPosition_Depth4()
        {
            var board = new Board(Board.StartFen);
            Assert.AreEqual(197281, board.Perft(4));
        }

        [Test]
        public void Kiwipete_Depth1()
        {
            var board = new Board(Board.KiwipeteFen);
            Assert.AreEqual(48, board.Perft(1));
        }

        [Test]
        public void Kiwipete_Depth2()
        {
            var board = new Board(Board.KiwipeteFen);
            Assert.AreEqual(2039, board.Perft(2));
        }

        [Test]
        public void Kiwipete_Depth3()
        {
            var board = new Board(Board.KiwipeteFen);
            Assert.AreEqual(97862, board.Perft(3));
        }
    }
}
