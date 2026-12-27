using System.Linq;
using AccessMod.Core;

namespace AccessMod
{
    /// <summary>Walks back through what was said. Answers to the mod's own keys are left out.</summary>
    internal static class Review
    {
        private static long _at = -1;

        public static void Register()
        {
            Commands.Register("OlderMessage", "key:Comma", () => Step(-1));
            Commands.Register("NewerMessage", "key:Period", () => Step(1));
        }

        private static void Step(int sign)
        {
            var said = Speech.Transcript.Newest(2000).Where(e => e.Value.Category != Category.Review && e.Value.Category != Category.Focus && e.Value.Category != Category.Detail).ToList();
            if (said.Count == 0)
            {
                Speech.Notice("message.none");
                return;
            }
            // Something new was said since, so the walk starts again from the newest.
            int index = _newest == said[said.Count - 1].Number ? said.FindIndex(e => e.Number == _at) : -1;
            _newest = said[said.Count - 1].Number;
            index = index < 0 ? said.Count - 1 : System.Math.Max(0, System.Math.Min(said.Count - 1, index + sign));
            _at = said[index].Number;
            var text = said[index].Value.Text;
            Speech.Raise(() => new TextShown { Category = Category.Review, Text = text, AnswersKeyPress = true });
        }

        private static long _newest = -1;
    }
}
