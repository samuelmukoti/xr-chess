using NUnit.Framework;
using XRChess.Core;

namespace XRChess.Tests.EditMode
{
    public class SmokeTests
    {
        [Test]
        public void Core_StartFen_Parses()
        {
            var board = new Board(Board.StartFen);
            Assert.AreEqual(20, board.GenerateLegalMoves().Count);
        }

        [Test]
        public void Core_FallbackEngine_Available()
        {
            var engine = new FallbackEngine();
            Assert.IsTrue(engine.IsAvailable);
        }
    }
}
