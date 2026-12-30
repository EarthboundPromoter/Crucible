using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AccessMod.Core;
using WrathAccess.UI.Graph;

static class Program
{
    static int _failed, _ran;
    static readonly List<string> Log = new List<string>();

    static void Is(string what, object expected, object actual)
    {
        _ran++;
        if (Equals(expected, actual)) return;
        _failed++;
        Console.WriteLine("FAIL " + what + "\n  expected: " + expected + "\n  actual:   " + actual);
    }

    static Strings NewStrings() => new Strings(Log.Add);
    static string IconName(string sprite) => sprite == "fire" ? "Fire" : sprite == "block" ? "Block" : sprite == "spell" ? "Spells" : sprite == "loss" ? "Health Loss" : sprite == "weak" ? "Weak" : sprite == "energy" ? "Energy" : null;
    static Markup NewMarkup() => new Markup(IconName, NewStrings(), Log.Add);
    static string Say(SpeechEvent e) => string.Join(" | ", new Composer(NewMarkup(), NewStrings()).Compose(e)
        .Select(m => m.Category + (m.Interrupts ? "!" : "") + ": " + m.Text));

    static int Main(string[] args)
    {
        MarkupTests(); SignTests(); SlotTests(); RitualTests(); FocusTests(); CombatTests(); MergerTests(); OutboxTests(); RouteTests(); KeyTests(); BindingTests(); StringTests(); RingTests(); GraphTests();
        KeyTests(args.Length > 0 ? args[0] : FindRepo());
        Console.WriteLine(_ran - _failed + " of " + _ran + " passed");
        return _failed == 0 ? 0 : 1;
    }

    static string FindRepo()
    {
        var folder = AppContext.BaseDirectory;
        while (folder != null && !File.Exists(Path.Combine(folder, "Directory.Build.props"))) folder = Path.GetDirectoryName(folder);
        return folder;
    }

    static void MarkupTests()
    {
        var m = NewMarkup();
        Is("null", "", m.Clean(null));
        Is("line break", "One. Two", m.Clean("One\nTwo"));
        Is("break after a stop", "One. Two", m.Clean("One.\r\n\r\nTwo"));
        Is("br", "One. Two", m.Clean("One<br>Two"));
        Is("trailing break", "back", m.Clean("back\n"));
        Is("colours go", "Hits twice.", m.Clean("Hits <color=#f8c53a>twice</color>."));
        Is("short colour", "Hits twice", m.Clean("Hits <#fff>twice"));
        Is("less-than is text", "if 2 < 3 or 4 > 1", m.Clean("if 2 < 3 or 4 > 1"));
        Is("icon named", "Deal 3 Fire", m.Clean("Deal 3<sprite name=\"fire\">"));
        Is("icon with its word", "Gain 2 Block.", m.Clean("Gain 2 <sprite name=\"block\"> Block."));
        Is("icon after its word", "Gain Block 2", m.Clean("Gain Block <sprite name=\"block\"> 2"));
        Is("plural picture, singular word", "Unlocked Spell", m.Clean("Unlocked <sprite name=\"spell\"> Spell"));
        Is("plural picture, plural word", "2 Spells.", m.Clean("2 <sprite name=\"spell\"> Spells."));
        Is("plural picture alone", "2 Spells.", m.Clean("2 <sprite name=\"spell\">."));
        Is("mark with no meaning", "Upload data", m.Clean("Upload data <sprite name=\"optionTooltip\">"));
        Is("die face", "If die 5: win", m.Clean("If <sprite name=\"dice5\">: win"));
        Is("die of any number", "half X (rounded up)", m.Clean("half <sprite name=\"diceX\"> (rounded up)"));
        Is("icon before punctuation", "Deal 3 Fire.", m.Clean("Deal 3 <sprite name=fire>."));
        Is("met", "active: If even. Draw", m.Clean("<style=\"Glow\">If even.</style> Draw"));
        Is("unmet", "If even", m.Clean("<style=Disable>If even</style>"));
        Is("other style", "If even", m.Clean("<style=Title>If even</style>"));
        Is("fraction", "3 of 5", m.Clean("3/5"));
        Is("times", "3 times 2", m.Clean("3\u00d72"));
        Is("plus", "plus 1 damage", m.Clean("+1 damage"));
        Is("plus coloured", "plus 1 damage", m.Clean("<color=#363636>+1</color> damage"));
        Is("minus", "minus 2 health", m.Clean("-2 health"));
        Is("range", "2 through 7", m.Clean("2-7"));
        Is("ellipsis", "Wait...", m.Clean("Wait..."));
        Is("stutter", "One. Two", m.Clean("One.. Two"));
        Log.Clear();
        Is("unknown icon speaks", "gain odd thing", m.Clean("gain <sprite name=odd_thing>"));
        m.Clean("<sprite name=odd_thing>");
        Is("unknown icon logged once", 1, Log.Count);
    }

    static string Icon(string name) => "<sprite name=\"" + name + "\">";

    static void SignTests()
    {
        var m = NewMarkup();
        string d1 = Icon("dice1"), d3 = Icon("dice3"), d5 = Icon("dice5"), x = Icon("dicex");
        Is("dice in a range", "Roll 2 dice, 1 through 3", m.Clean("Roll 2 " + d1 + "-" + d3));
        Is("one die in a range", "Roll 1 die, 1 through 3", m.Clean("Roll 1 " + d1 + "-" + d3));
        Is("dice in a range, no count", "Roll die, 1 through 3", m.Clean("Roll " + d1 + "-" + d3));
        Is("the condition met", "If 1 through 5, active: Gain 4 Block. If 6: Gain 1 Fire.", m.Clean("<style=\"Glow\"><style=Req>If " + d1 + "-" + d5 + "</style>: Gain 4 " + Icon("block")
            + ".</style>\n<style=\"Disable\"><style=Req>If " + Icon("dice6") + "</style>: Gain 1 " + Icon("fire") + ".</style>"));
        Is("value of the die", "Deal X Damage", m.Clean("Deal " + x + " Damage"));
        Is("minus the die", "minus X Countdown", m.Clean("-" + x + " Countdown"));
        Is("minus next to a picture", "minus 2 Block", m.Clean("-2" + Icon("block")));
        Is("percent", "50 percent more", m.Clean("50% more"));
        Is("x before", "times 3", m.Clean("x3").Trim());
        Is("x after", "2 times Damage", m.Clean("2x Damage"));
        Is("a word with x", "Fix 2 axes", m.Clean("Fix 2 axes"));
        Is("equals", "1 equals 2", m.Clean("1=2"));
        Is("arrow", "3 becomes 4", m.Clean("3 \u2192 4"));
        Is("per turn", "plus 1 per turn", m.Clean("+1/turn"));
        Is("open end", "750 or more Gold", m.Clean("750+ Gold"));
        Is("count", "Ignited 3", m.Clean("Ignited (x3)"));
        Is("running total", "Apply Weak. Currently 3 Weak.", m.Clean("Apply " + Icon("weak") + "\n(3 " + Icon("weak") + ")"));
        Is("words in brackets stay", "Heal (rounded up)", m.Clean("Heal (rounded up)"));
        Is("singular beside plural", "1 Spell", m.Clean("1 " + Icon("spell") + " Spell"));
        Is("lost and loss", "Health Lost: 4", m.Clean(Icon("loss") + " Health Lost: 4"));
        Is("lines", "Gain 2|Lose 1", string.Join("|", m.Lines("Gain 2\n\nLose 1\n")));
        Is("the ritual's amount now", "minus 4 Countdown", m.Clean("<style=Disable>-2</style>/<style=Glow>-4</style>/<style=Disable>-6</style> Countdown"));
        Is("a dash is no minus", "well-known 2nd-hand", m.Clean("well-known 2nd-hand"));
    }

    static void SlotTests()
    {
        string Tell(IEnumerable<Slot> slots, bool equal = false, int total = 0, bool max = false) => new SlotWording(NewStrings(), "even", "odd").Tell(slots, equal, total, max);
        Slot Any() => new Slot(); Slot In(int lo, int hi) => new Slot { Min = lo, Max = hi };
        Slot Held(int v) => new Slot { Holds = v.ToString(), Value = v };
        Slot Down(int left, int full) => new Slot { IsCountdown = true, Left = left, Full = full };
        Is("untouched countdown", "Countdown 8, max", Tell(new[] { Down(8, 8) }));
        Is("countdown", "Countdown 3", Tell(new[] { Down(3, 8) }));
        Is("countdown with its max", "Countdown 3, 8 max", Tell(new[] { Down(3, 8) }, max: true));
        Is("untouched, max on", "Countdown 8, max", Tell(new[] { Down(8, 8) }, max: true));
        Is("over its max", "Countdown 10", Tell(new[] { Down(10, 8) }));
        Is("filled", null, Tell(new[] { Down(0, 8) }));
        Is("exact", "needs 2 exact", Tell(new[] { In(2, 2) }));
        Is("range", "needs 3 through 6", Tell(new[] { In(3, 6) }));
        Is("or more", "needs 3 or more", Tell(new[] { In(3, -1) }));
        Is("or less", "needs 3 or less", Tell(new[] { In(-1, 3) }));
        Is("even", "needs even", Tell(new[] { new Slot { Parity = Parity.Even } }));
        Is("odd", "needs odd", Tell(new[] { new Slot { Parity = Parity.Odd } }));
        Is("any die", "needs any die", Tell(new[] { Any() }));
        Is("any pair", "needs pair, any", Tell(new[] { Any(), Any() }, true));
        Is("a pair in a range", "needs pair, 3 through 6", Tell(new[] { In(3, 6), In(3, 6) }, true));
        Is("half a pair", "has 4, needs 4 exact", Tell(new[] { Held(4), Any() }, true));
        Is("unlike", "needs 2 dice, one even, one 4 or more", Tell(new[] { new Slot { Parity = Parity.Even }, In(4, -1) }));
        Is("total", "needs 2 dice totaling 7", Tell(new[] { Any(), Any() }, false, 7));
        Is("half a total", "has 3, needs total of 7", Tell(new[] { Held(3), Any() }, false, 7));
        Is("alike", "needs 2 dice, each 3 or more", Tell(new[] { In(3, -1), In(3, -1) }));
        Is("two of anything", "needs 2 dice, any", Tell(new[] { Any(), Any() }));
        Is("full", "has 3", Tell(new[] { Held(3) }));
    }

    static void RitualTests()
    {
        string raw = "<style=Disable>-2</style>/<style=Glow>-4</style>/<style=Disable>-6</style> Countdown\n<style=\"Disable\"><style=Req>3" + Icon("energy") + "</style>: Gain 1 " + Icon("fire") + "</style>";
        Is("what it would do now", "minus 4 Countdown", NewMarkup().Clean(RitualText.Now(raw)));
        Is("lit line loses its condition", "Gain 1 Fire", NewMarkup().Clean(RitualText.Now("<style=\"Glow\"><style=Req>3" + Icon("energy") + "</style>: Gain 1 " + Icon("fire") + "</style>")));
        string At(int n) => NewMarkup().Clean(RitualText.At(raw, n, 3, (asks, has) => has >= asks));
        Is("with one", "minus 2 Countdown", At(1));
        Is("with three", "minus 6 Countdown. Gain 1 Fire", At(3));
        Is("written out plainly", "minus 4 Countdown", NewMarkup().Clean(RitualText.At("-2/-4/-6 Countdown", 2, 3, (asks, has) => has >= asks)));
    }

    static FocusLanded Focus(params string[] parts) => new FocusLanded { Parts = parts.ToList() };

    static void FocusTests()
    {
        Is("parts", "Focus!: Fireball, needs 4 or more", Say(Focus("Fireball", null, "needs 4 or more")));
        Is("nothing", "", Say(Focus()));
        var landing = Focus("die 4");
        landing.Headings.AddRange(new[] { "Dice", "Dice" });
        landing.Index = 1; landing.Count = 3;
        landing.After.Add("Long text");
        Is("heading, place and longer text", "Focus!: Dice. die 4, 1 of 3 | Detail: Long text", Say(landing));
        landing.Waits = true;
        Is("the game's own move cuts nothing", "Focus: Dice. die 4, 1 of 3 | Detail: Long text", Say(landing));
        var card = Focus("1. Flame Hunger", "", "Valid", "Roll 2 dice, 1 through 3", "Countdown 2", "3 of 3 charges");
        card.Sentences = true;
        Is("a card", "Focus!: 1. Flame Hunger. Valid. Roll 2 dice, 1 through 3. Countdown 2. 3 of 3 charges", Say(card));
        Is("changed part", "Focus!: held", Say(new PartChanged { Text = "held", AnswersKeyPress = true }));
        Is("no details", "Review!: nothing more", Say(new Details()));
        var details = new Details();
        details.Passages.Add(new Passage("Burn", "Hurts each turn."));
        details.Passages.Add(new Passage(null, "More"));
        Is("details", "Review!: Burn. Hurts each turn. More", Say(details));
        var heard = new[] { "Potion", "Gain 3 Foresight." };
        var fresh = Passage.Fresh(new[] { new Passage("Foresight", "Roll more."), new Passage("Potion", "Gain 3 Foresight."), new Passage("Foresight", "Roll more."),
            new Passage("Potion", null), new Passage(null, null), new Passage("Charges", "Spent by casting.") }, heard, t => t ?? "");
        Is("nothing twice", "Foresight, Charges", string.Join(", ", fresh.Select(p => p.Title)));
        Is("shown text", "Warning: Not enough", Say(new TextShown { Category = Category.Warning, Text = "Not enough" }));
        Is("notice", "Review!: no spell 7", Say(new ModNotice { Key = "die.no-spell", Args = new object[] { 7 }, AnswersKeyPress = true }));
    }

    static readonly Fighter You = new Fighter { Id = "you", IsYou = true };
    static readonly Fighter Rat = new Fighter { Id = "rat", Name = "Rat", Number = 2 };
    static readonly Fighter Boss = new Fighter { Id = "boss", Name = "Boss" };

    static void CombatTests()
    {
        var dice = new List<DieState> { new DieState { Value = 3 }, new DieState { Value = 6, Enchant = "Gold" } };
        Is("turn", "Turn: Turn 2. Dice 3, 6 Gold", Say(new TurnStarted { Round = 2, Dice = dice }));
        Is("turn without dice", "Turn: Turn 2", Say(new TurnStarted { Round = 2 }));
        Is("intent", "Intent: Rat 2: 5 Fire, Block", Say(new IntentShown { Who = Rat, Effects = { "5<sprite name=fire>", "Block" } }));
        Is("changed intent", "Intent: Boss now: 9", Say(new IntentShown { Who = Boss, Effects = { "9" }, Changed = true }));
        Is("no intent", "", Say(new IntentShown { Who = Boss }));
        Is("hit", "Result: Boss takes 4", Say(new HealthShown { Who = Boss, Before = 10, After = 6 }));
        Is("hit on you", "Result: You take 4", Say(new HealthShown { Who = You, Before = 10, After = 6 }));
        Is("heal", "Result: You heal 3", Say(new HealthShown { Who = You, Before = 6, After = 9 }));
        Is("no change", "", Say(new HealthShown { Who = You, Before = 6, After = 6 }));
        Is("pop", "Result: Rat 2: Blocked", Say(new PopShown { Who = Rat, Text = "Blocked" }));
        Is("pop over nobody", "Result: Blocked", Say(new PopShown { Text = "Blocked" }));
        Is("pop over something nameless", "Result: Blocked", Say(new PopShown { Who = new Fighter { Id = 1 }, Text = "Blocked" }));
        Is("status", "Status: Rat 2, plus 3 Burn", Say(new StatusShown { Who = Rat, Status = "Burn", Change = 3, Now = 5 }));
        Is("status gone", "Status: You, Burn gone", Say(new StatusShown { Who = You, Status = "Burn", Gone = true }));
        Is("status down", "Status: Boss, minus 1 Burn", Say(new StatusShown { Who = Boss, Status = "Burn", Change = -1, Now = 1 }));
        Is("status without a number", "Status: Boss, Stun", Say(new StatusShown { Who = Boss, Status = "Stun" }));
        Is("block", "Result: You block 5", Say(new BlockShown { Who = You, Blocked = 5 }));
        Is("block with what is left", "Result: You block 5, 5 left", Say(new BlockShown { Who = You, Blocked = 5, Left = 5 }));
        Is("block broken", "Result: Rat 2 blocks 5. Block broken", Say(new BlockShown { Who = Rat, Blocked = 5, Left = 0, Broken = true }));
        Is("death", "Result: Rat 2 dies", Say(new FighterDied { Who = Rat }));
        Is("your death", "Result: You die", Say(new FighterDied { Who = You }));
        Is("arrival", "Result: Boss appears, 30 of 30 health", Say(new FighterArrived { Who = Boss, Health = 30, MaxHealth = 30 }));
        Is("acts", "Result: Boss acts", Say(new FighterActs { Who = Boss }));
        Is("victory", "Turn: Victory", Say(new FightEnded { Ending = Ending.Victory }));
        Is("new dice", "Result: Rolled 3, 6 Gold.", Say(new DiceShown { Dice = dice }));
        Is("fight", "Turn: Fight: Rat 2 8 health, Boss 30 health", Say(new FightStarted { Fighters =
        {
            new FighterState { Who = Rat, Health = 8, MaxHealth = 8 }, new FighterState { Who = Boss, Health = 30, MaxHealth = 30 },
        } }));
        var reply = new Reply();
        reply.Lines.Add(new FighterState { Who = You, Health = 20, MaxHealth = 40, Statuses = { "Burn 2" } });
        reply.Lines.Add(new DiceLeft());
        Is("reply", "Review!: You, 20 of 40 health, Burn 2. no dice left", Say(reply));
        Is("empty reply", "Review!: no enemy shows what it will do", Say(new Reply { EmptyKey = "intent.none" }));
        string Preview(Action<PreviewShown> fill) { var p = new PreviewShown(); fill(p); return Say(p); }
        PreviewEffect Effect(string text, EffectKind kind) => new PreviewEffect { Text = text, Kind = kind };
        StatusShown Gets(string name, int change, int now) => new StatusShown { Status = name, Change = change, Now = now, Gone = now == 0 };
        Is("preview of a gain", "Preview: Preview: You, plus 3 Block to 13", Preview(p => p.Outcomes.Add(new PreviewShown.Outcome { Who = You, Statuses = { Gets("Block", 3, 13) },
            Effects = { Effect("3<sprite name=block>", EffectKind.Status) } })));
        Is("preview of a first gain", "Preview: Preview: You, plus 3 Block", Preview(p => p.Outcomes.Add(new PreviewShown.Outcome { Who = You, Statuses = { Gets("Block", 3, 3) } })));
        Is("preview of a hit", "Preview: Preview: Rat 2 takes 3, 4 after, plus 4 Weak", Preview(p => p.Outcomes.Add(new PreviewShown.Outcome { Who = Rat, Before = 7, Health = 4,
            Effects = { Effect("<color=#FF0000>3</color><sprite name=fire>", EffectKind.Damage), Effect("4<sprite name=weak>", EffectKind.Status) } })));
        Is("preview of a hit on Block", "Preview: Preview: Rat 2 takes 1, 6 after, Block gone, 3 Fire", Preview(p => p.Outcomes.Add(new PreviewShown.Outcome { Who = Rat, Before = 7, Health = 6,
            Statuses = { Gets("Block", -2, 0) }, Effects = { Effect("3<sprite name=fire>", EffectKind.Damage) } })));
        Is("preview of a kill", "Preview: Preview: Rat 2, KILL. Twice", Preview(p =>
        {
            p.Note = "Twice";
            p.Outcomes.Add(new PreviewShown.Outcome { Who = Rat, Before = 3, Health = 0, DeathWord = "KILL", Effects = { Effect("5<sprite name=fire>", EffectKind.Damage) } });
        }));
        Is("preview of healing", "Preview: Preview: You heal 3, 13 after", Preview(p => p.Outcomes.Add(new PreviewShown.Outcome { Who = You, Before = 10, Health = 13, Effects = { Effect("3 Health", EffectKind.Heal) } })));
        Is("preview without a number", "Preview: Preview: Boss, Stun", Preview(p => p.Outcomes.Add(new PreviewShown.Outcome { Who = Boss, Effects = { Effect("Stun", EffectKind.Status) } })));
        Is("preview of charges", "Preview: Preview: Kindle, plus 1 charge to 3", Preview(p => p.Charges.Add(new StatusShown { Status = "Kindle", Change = 1, Now = 3 })));
        Is("empty preview", "", Say(new PreviewShown()));
    }

    static void MergerTests()
    {
        string Run(Action<HitMerger> act)
        {
            var said = new List<string>();
            var merger = new HitMerger(NewMarkup().Clean, e => said.Add(Say(e)));
            act(merger);
            merger.Flush();
            return string.Join(" / ", said);
        }
        var hit = new HealthShown { Who = Boss, Before = 10, After = 6 };
        Is("number and bar are one line", "Result: Boss takes 4",
            Run(m => { m.Pop(new PopShown { Who = Boss, Text = "4" }); m.Health(hit); }));
        Is("a number with no bar is kept", "Result: Boss: 4", Run(m => m.Pop(new PopShown { Who = Boss, Text = "4" })));
        Is("a bar that stands still keeps the number", "Result: Boss: 4", Run(m =>
        {
            m.Pop(new PopShown { Who = Boss, Text = "4" });
            m.Health(new HealthShown { Who = Boss, Before = 6, After = 6 });
        }));
        Is("someone else's bar", "Result: Rat 2: 4 / Result: Boss takes 4",
            Run(m => { m.Pop(new PopShown { Who = Rat, Text = "4" }); m.Health(hit); }));
        Is("two hits", "Result: Boss takes 4 / Result: Boss takes 1", Run(m =>
        {
            m.Pop(new PopShown { Who = Boss, Text = "4" }); m.Health(hit);
            m.Pop(new PopShown { Who = Boss, Text = "1" }); m.Health(new HealthShown { Who = Boss, Before = 6, After = 5 });
        }));
        Is("status and its pop", "Status: Boss, plus 2 Burn", Run(m =>
        {
            m.Status(new StatusShown { Who = Boss, Status = "Burn", Change = 2, Now = 2 });
            m.Pop(new PopShown { Who = Boss, Text = "Burn" });
        }));
        Is("status and its pop drawn as a picture", "Status: Boss, plus 2 Burn", Run(m =>
        {
            m.Status(new StatusShown { Who = Boss, Status = "Burn", Change = 2, Now = 2 });
            m.Pop(new PopShown { Who = Boss, Text = "<color=#FF0000FF>Burn</color>" });
        }));
        var spent = new StatusShown { Who = You, Status = "Block", Change = -5, Now = 5, IsBlock = true };
        var hurt = new HealthShown { Who = You, Before = 10, After = 8 };
        Is("a hit half blocked", "Result: You block 5. Block broken / Result: You take 2", Run(m =>
        {
            m.Block(new BlockShown { Who = You, Blocked = 5 });
            Is("belongs to the hit", true, m.Took(new StatusShown { Who = You, Status = "Block", Change = -5, Gone = true, IsBlock = true }, false));
            m.Pop(new PopShown { Who = You, Text = "2" }); m.Health(hurt);
        }));
        Is("block left over", "Result: You block 5", Run(m => { m.Block(new BlockShown { Who = You, Blocked = 5 }); m.Took(spent, false); }));
        Is("block left over, told", "Result: You block 5, 5 left", Run(m => { m.Block(new BlockShown { Who = You, Blocked = 5 }); m.Took(spent, true); }));
        Is("block never settled", "Result: You block 5", Run(m => m.Block(new BlockShown { Who = You, Blocked = 5 })));
        Is("block lost without a hit", false, new HitMerger(NewMarkup().Clean, e => { }).Took(spent, false));
        Is("a word over nobody", "Result: Boom", Run(m => m.Pop(new PopShown { Text = "Boom" })));
    }

    static void RouteTests()
    {
        Spot At(int row, string kind, bool seen = true) => new Spot { Row = row, Kind = kind, Seen = seen };
        var start = At(0, null); var left = At(1, "Shard"); var right = At(1, "Shard");
        var elite = At(2, "Elite"); var ev = At(2, "Event"); var shop = At(3, "Shop"); var far = At(4, "Elite"); var fog = At(4, "Battle", false); var end = At(5, null);
        start.Next.AddRange(new[] { left, right }); left.Next.Add(elite); right.Next.AddRange(new[] { elite, ev });
        elite.Next.Add(shop); ev.Next.Add(shop); shop.Next.AddRange(new[] { far, fog }); far.Next.Add(end); fog.Next.Add(end);
        var routes = new Routes(new[] { start, left, right, elite, ev, shop, far, fog, end });
        string Told(Spot from, bool self) => string.Join(", ", routes.Count(from, self).OrderBy(r => r.Kind, StringComparer.Ordinal).Select(r => r.Kind + " " + r.Min + "-" + r.Max));
        Is("ways from the start", "Elite 0-1, Event 0-1, Shard 1-1, Shop 1-1", Told(start, false));
        Is("a way counts its own tile", "Elite 1-1, Shard 1-1, Shop 1-1", Told(left, true));
        Is("fog ahead", "True", routes.FogAhead(start).ToString());
        Is("a line leads there", "Yes", routes.Between(start, ev).ToString());
        Is("no line leads there", "No", routes.Between(left, ev).ToString());
        Is("behind", "No", routes.Between(ev, left).ToString());
        Is("an elite seen through the fog", "Unknown", routes.Between(start, far).ToString());
        Is("past a broken row, even if seen", "Unknown", routes.Between(start, end).ToString());
        var clear = new Routes(new[] { far, end });
        Is("no fog left", "False", clear.FogAhead(far).ToString());
    }

    static void KeyTests()
    {
        KeyQueue<char> Queue() => new KeyQueue<char>(new Dictionary<char, string> { ['^'] = "Shift" });
        string Drain(KeyQueue<char> q)
        {
            var all = new List<string>();
            while (q.Count > 0) { var p = q.Take(); all.Add(string.Join("+", p.Held) + p.Key); }
            return string.Join(" ", all);
        }
        KeyValuePair<char, bool> K(char key, bool down) => new KeyValuePair<char, bool>(key, down);
        var one = Queue();
        one.Report(new[] { K('^', true) }); one.Report(new[] { K('t', true) }); one.Report(new[] { K('^', false) }); one.Report(new[] { K('t', false) });
        Is("a whole Shift+Tab within one frame", "Shiftt", Drain(one));
        var two = Queue();
        two.Report(new[] { K('t', true) }); two.Report(new[] { K('t', true) }); two.Report(new[] { K('t', false) }); two.Report(new[] { K('t', true) });
        Is("two taps, and a held key told twice", "t t", Drain(two));
        two.Forget(key => true); two.Report(new[] { K('t', true) });
        Is("let go unheard", "t", Drain(two));
        var three = Queue();
        three.Report(new[] { K('t', true), K('^', true) });
        Is("both in one report", "Shiftt", Drain(three));
    }

    static void OutboxTests()
    {
        var box = new Outbox();
        box.Add(new Message(Category.Announcement, "news", false));
        box.Add(new Message(Category.Focus, "item", true));
        box.Add(new Message(Category.Focus, "item", true));
        box.Add(new Message(Category.Review, "reply", true));
        box.Add(new Message(Category.Announcement, "news", false));
        Is("order", "item! reply news news", string.Join(" ", box.Drain().Select(m => m.Text + (m.Interrupts ? "!" : ""))));
        Is("drained", 0, box.Drain().Count);
        var focus = new Message(Category.Focus, "item", true);
        var about = new Message(Category.Detail, "about", false);
        var both = new List<Message> { focus, about };
        Is("interrupt handed on", true, Outbox.KeepInterrupt(both, new List<Message> { about })[0].Interrupts);
        Is("interrupt left alone", false, Outbox.KeepInterrupt(both, new List<Message> { focus, about })[1].Interrupts);
    }

    static void BindingTests()
    {
        var none = new HashSet<string>();
        var ctrl = new HashSet<string> { "Ctrl" };
        var shift = new HashSet<string> { "Shift" };
        var k = Binding.Parse("key:K");
        var ctrlUp = Binding.Parse("key: Ctrl + UpArrow");
        Is("plain fires", true, k.Fires(true, none));
        Is("plain not with ctrl", false, k.Fires(true, ctrl));
        Is("chord fires", true, ctrlUp.Fires(true, ctrl));
        Is("chord not bare", false, ctrlUp.Fires(true, none));
        Is("not pressed", false, k.Fires(false, none));
        var bound = new[] { k, ctrlUp, Binding.Parse("key:Tab"), Binding.Parse("key:Shift+Tab") };
        Is("shift ignored where unbound", true, Binding.IgnoresShift("K", shift, bound));
        Is("shift kept where bound", false, Binding.IgnoresShift("tab", shift, bound));
        Is("spoken name", "Ctrl Up Arrow", ctrlUp.ToString());
        foreach (var bad in new[] { "Q", "key:", "key:Q+E", "mouse:left", "pad:a", "key:Ctrl+" })
        {
            bool threw = false;
            try { Binding.Parse(bad); } catch (FormatException) { threw = true; }
            Is("rejects " + bad, true, threw);
        }
    }

    static void StringTests()
    {
        Log.Clear();
        var s = NewStrings();
        Is("overrides", 2, s.LoadOverrides(new[] { "# note", "", "sign.plus = and", "nonsense", "no.such = x", "sign.of = {0} {9}" }));
        Is("override used", "and", s.Get("sign.plus"));
        Is("bad override falls back", "1 of 2", s.Get("sign.of", 1, 2));
        Is("missing key speaks itself", "no.key", s.Get("no.key"));
        Is("all four faults logged", 4, Log.Count);
    }

    /// <summary>Every key the source names is in the table, and is given as many values as its wording has places.</summary>
    static void KeyTests(string repo)
    {
        var s = NewStrings();
        var files = new[] { "src", "bridge" }.Where(f => Directory.Exists(Path.Combine(repo, f))).SelectMany(f => Directory.GetFiles(Path.Combine(repo, f), "*.cs", SearchOption.AllDirectories))
            .Where(f => !f.Replace('\\', '/').Contains("/obj/")).ToList();
        int seen = 0;
        foreach (var file in files)
        {
            var code = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(code, "(?:\\bS|Strings\\.Get|_strings\\.Get|Notice|EmptyKey = |Key = )\\(?\"([a-z][a-z.-]*[a-z])\""))
            {
                seen++;
                Is("the key " + m.Groups[1].Value + " in " + Path.GetFileName(file), true, s.Has(m.Groups[1].Value));
            }
            foreach (Match m in Regex.Matches(code, "Commands\\.Register\\(\"([A-Za-z]+)\"\\s*,"))
            {
                seen++;
                Is("help for " + m.Groups[1].Value, true, s.Has("command." + m.Groups[1].Value));
            }
        }
        Is("the source was read", true, seen > 100);
    }

    static void RingTests()
    {
        var ring = new Ring<string>(3);
        Is("empty", 0, ring.Read(0, 10).Count);
        foreach (var x in "abcde") ring.Add(x.ToString());
        Is("wraps", "3c4d5e", string.Concat(ring.Read(0, 10).Select(e => e.Number + e.Value)));
        Is("since", "5e", string.Concat(ring.Read(4, 10).Select(e => e.Number + e.Value)));
        Is("newest", "4d5e", string.Concat(ring.Newest(2).Select(e => e.Number + e.Value)));
        Is("wait times out", false, ring.WaitPast(5, 20));
        var waiting = Task.Run(() => ring.WaitPast(5, 5000));
        ring.Add("f");
        Is("wait wakes", true, waiting.Result);
    }

    static void GraphTests()
    {
        ControlId Id(string s) => ControlId.Structural(s);
        NodeVtable Node(string s) => new NodeVtable { Announcements = new[] { NodeAnnouncement.Static(s) } };
        var dice = new List<string> { "d1", "d2", "d3" };
        var spells = new List<string> { "s1", "s2" };
        // As the board of a fight builds itself.
        GraphRender Board()
        {
            var b = new GraphBuilder();
            foreach (var group in new[] { ("dice", dice), ("spells", spells) })
            {
                b.BeginStop(group.Item1).PushContext(group.Item1);
                foreach (var one in group.Item2) b.AddItem(Id(one), Node(one));
                b.PopContext();
                for (int i = 1; i < group.Item2.Count; i++)
                {
                    b.Connect(Id(group.Item2[i - 1]), GraphDir.Right, Id(group.Item2[i]));
                    b.Connect(Id(group.Item2[i]), GraphDir.Left, Id(group.Item2[i - 1]));
                }
            }
            return b.Build();
        }
        var state = new GraphState();
        var graph = new KeyGraph(Board, state);
        graph.Rerender();
        object At() => graph.CurrentNode.Id.StructuralKey;
        Is("starts on the first die", "d1", At());
        Is("place among the dice", "1 of 3", graph.CurrentNode.PositionIndex + " of " + graph.CurrentNode.PositionCount);
        Is("group name", "dice", graph.CurrentNode.Parent.Vtable.Announcements[0].Text());
        graph.Move(GraphDir.Right);
        Is("right", "d2", At());
        graph.Move(GraphDir.Down);
        Is("down walks the same group", "d3", At());
        graph.MoveToEdge(GraphDir.Left);
        Is("home", "d1", At());
        graph.MoveStop(1, true);
        Is("tab", "s1", At());
        graph.MoveStop(1, true);
        Is("tab wraps", "d1", At());
        graph.Move(GraphDir.Right);
        dice.Remove("d2");
        graph.Rerender();
        Is("focus survives its die being used", true, graph.CurrentNode != null);
        state.NextSuggestedMove = Id("s2");
        graph.Rerender();
        Is("sent on to a spell", "s2", At());
        dice.Clear();
        graph.Rerender();
        Is("an empty group changes nothing", "s2", At());
        Is("pressing nothing", false, graph.Activate());

        // As the map builds itself: rows of different lengths, up and down to the nearest.
        GraphRender Map()
        {
            var b = new GraphBuilder().BeginStop("map").PushContext("map");
            b.StartRow().AddItem(Id("top"), Node("top")); b.EndRow();
            b.StartRow();
            foreach (var one in new[] { "l", "m", "r" }) b.AddItem(Id(one), Node(one));
            b.EndRow();
            b.PopContext();
            b.Connect(Id("top"), GraphDir.Down, Id("m"));
            foreach (var one in new[] { "l", "m", "r" }) b.Connect(Id(one), GraphDir.Up, Id("top"));
            return b.SetStart(Id("r")).Build();
        }
        graph = new KeyGraph(Map, new GraphState());
        graph.Rerender();
        Is("starts on the way ahead", "r", At());
        graph.Move(GraphDir.Up);
        Is("up to the next row", "top", At());
        graph.Move(GraphDir.Down);
        Is("down to the nearest", "m", At());
        graph.Move(GraphDir.Left);
        Is("along the row", "l", At());
        Is("the end of the row", false, graph.Move(GraphDir.Left).Moved);

        // As a fight builds itself: a row to a stop, one under another.
        var rows = new Dictionary<string, List<string>>
        {
            ["units"] = new List<string> { "you", "rat" }, ["dice"] = new List<string> { "a", "b", "c" },
            ["spells"] = new List<string> { "k", "l" }, ["potions"] = new List<string>(), ["turn"] = new List<string> { "end" },
        };
        GraphRender Fight()
        {
            var b = new GraphBuilder().JoinStops("units", "dice", "spells", "potions", "turn");
            foreach (var row in rows.Where(r => r.Value.Count > 0))
            {
                b.BeginStop(row.Key).StartRow();
                foreach (var one in row.Value)
                {
                    var node = Node(one);
                    node.SpeaksOwnPosition = row.Key != "dice" || one == "pouch";
                    b.AddItem(Id(one), node);
                }
                b.EndRow();
            }
            return b.SetStart(Id("a")).Build();
        }
        graph = new KeyGraph(Fight, new GraphState());
        graph.Rerender();
        Is("a fight starts on the dice", "a", At());
        graph.Move(GraphDir.Right); graph.Move(GraphDir.Down);
        Is("down to the spells", "k", At());
        graph.Move(GraphDir.Right); graph.Move(GraphDir.Down);
        Is("an empty row is passed over", "end", At());
        Is("no way below the last row", false, graph.Move(GraphDir.Down).Moved);
        graph.Move(GraphDir.Up);
        Is("a row keeps its place", "l", At());
        graph.Move(GraphDir.Up);
        Is("so does the next", "b", At());
        Is("a die has its place", "2 of 3", graph.CurrentNode.PositionIndex + " of " + graph.CurrentNode.PositionCount);
        graph.MoveToEdge(GraphDir.Right);
        Is("the last of the row", "c", At());
        graph.MoveToEdge(GraphDir.Down);
        Is("an edge is never in another row", "c", At());
        rows["dice"].Add("pouch"); rows["dice"].Remove("c");
        graph.Rerender();
        Is("a used die gives way to the one before it", "b", At());
        Is("the pouch isn't counted among the dice", "2 of 2", graph.CurrentNode.PositionIndex + " of " + graph.CurrentNode.PositionCount);
        graph.Move(GraphDir.Left); rows["dice"].Remove("a"); graph.Rerender();
        Is("or to the one after it", "b", At());
        rows["dice"].Clear(); graph.Rerender();
        Is("with no dice left, on to the spells", "l", At());
        graph.Move(GraphDir.Up);
        Is("up past the empty dice", "you", At());
        Is("no place is said for a unit", 0, graph.CurrentNode.PositionCount);
    }
}
