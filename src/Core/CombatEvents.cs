using System.Collections.Generic;

namespace AccessMod.Core
{
    /// <summary>Someone in the fight. The number is set only when another one has the same name.</summary>
    public sealed class Fighter
    {
        public object Id;
        public string Name;
        public int? Number;
        public bool IsYou;
    }

    public sealed class TurnStarted : SpeechEvent
    {
        public int Round;
        public List<DieState> Dice = new List<DieState>();
    }

    public sealed class DieState
    {
        public int Value;
        public string Enchant;
    }

    /// <summary>What one enemy shows it will do.</summary>
    public sealed class IntentShown : SpeechEvent
    {
        public Fighter Who;
        public List<string> Effects = new List<string>();
        public bool Changed;    // since it was last said this turn
    }

    /// <summary>A health bar moved.</summary>
    public sealed class HealthShown : SpeechEvent
    {
        public Fighter Who;
        public int Before, After;
    }

    /// <summary>Text that popped up over someone.</summary>
    public sealed class PopShown : SpeechEvent
    {
        public Fighter Who;     // null when it belongs to nobody
        public string Text;
    }

    public sealed class StatusShown : SpeechEvent
    {
        public Fighter Who;
        public string Status;
        public string Stacks;   // as the game shows them; null when it shows no number
        public bool Gone;
    }

    public sealed class FighterDied : SpeechEvent
    {
        public Fighter Who;
    }

    public sealed class FighterArrived : SpeechEvent
    {
        public Fighter Who;
        public int Health, MaxHealth;
    }

    /// <summary>A spell, potion, ritual or artifact went off.</summary>
    public sealed class ItemUsed : SpeechEvent
    {
        public string Name;
    }

    /// <summary>Dice that came up during the turn, outside the roll that starts it.</summary>
    public sealed class DiceShown : SpeechEvent
    {
        public List<DieState> Dice = new List<DieState>();
    }

    public enum Ending { Victory, Defeat }

    public sealed class FightEnded : SpeechEvent
    {
        public Ending Ending;
    }

    /// <summary>What the game draws over the board to show what would happen.</summary>
    public sealed class PreviewShown : SpeechEvent
    {
        public sealed class Outcome
        {
            public Fighter Who;
            public int? Health;         // set only when it would change
            public string DeathWord;    // the game's own word, drawn instead of the number
            public List<KeyValuePair<string, string>> Statuses = new List<KeyValuePair<string, string>>();
            public List<string> Texts = new List<string>();     // each effect on them, as the game words it
        }

        public List<Outcome> Outcomes = new List<Outcome>();
        public List<KeyValuePair<string, int>> Uses = new List<KeyValuePair<string, int>>();
        public string Note;
        public bool Empty => Outcomes.Count == 0 && Uses.Count == 0 && string.IsNullOrEmpty(Note);
    }

    /// <summary>A fight opened, with everyone standing in it.</summary>
    public sealed class FightStarted : SpeechEvent
    {
        public List<FighterState> Fighters = new List<FighterState>();
    }

    /// <summary>Someone's health and statuses as they stand.</summary>
    public sealed class FighterState : SpeechEvent
    {
        public Fighter Who;
        public int Health, MaxHealth;
        public List<string> Statuses = new List<string>();
    }

    /// <summary>An enemy starts its action.</summary>
    public sealed class FighterActs : SpeechEvent
    {
        public Fighter Who;
    }

    /// <summary>The dice that can still be used.</summary>
    public sealed class DiceLeft : SpeechEvent
    {
        public List<DieState> Dice = new List<DieState>();
    }

    /// <summary>The answer to a key: several facts as one message that cuts what is being said.</summary>
    public sealed class Reply : SpeechEvent
    {
        public List<SpeechEvent> Lines = new List<SpeechEvent>();
        public string EmptyKey = "nothing.here";
    }
}
