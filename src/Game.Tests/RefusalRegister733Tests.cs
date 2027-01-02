using System.Text.RegularExpressions;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 733. The general guard: a refusal without a text reaches the player only on purpose. Every
/// <c>new Verdict.Refused(...)</c> of the product that carries no text of its own is on the register below, with the
/// reason that nobody reads an empty line there. A new refusal without a text fails the test until its author gives it a
/// text (<c>AbilityRules.TranslatePortText</c>) or puts it on the register and says why. A window turns a refusal without a
/// text into no window at all (<c>GameMap.ShowRefusalWarning</c>), so a register entry is a decision and not a slip.
/// The census of the item lists each entry with the window that could show it (docs/specs/deviations.md section 342).
///
/// What the guards catch and what they do not. They catch a new <c>new Verdict.Refused(...)</c> with no argument, with null, with
/// an empty string, or with a computed argument (the scan reads the source and finds each creation, also one that is stored in a
/// local first). They catch every new read of the text or the reason of a verdict, so a window cannot show an empty line again
/// through a local or a null-forgiving operator. They catch a new member that hands on the answer of a silent member by a plain
/// call in one line. They do not catch a forward through a local, a verdict read through a receiver whose name has neither
/// verdict nor refus in it, and a format string that is empty. Those take a trick, and the review of the change is the guard.
/// </summary>
public sealed class RefusalRegister733Tests
{
    // Why nobody reads the empty line of a refusal. A kind is a rule that the entries of that kind share.
    private const string Busy = "The player is busy: an order runs, it is not the turn of the player, the game is over, or the turn timer ran out. The screen already shows that state.";
    private const string ButtonHidden = "The button that asks is hidden or grey while the answer is a refusal, so no click reaches it.";
    private const string WindowCloses = "The window that asks closes before it asks, because its subject left the game.";
    private const string AiOnly = "Only a computer player and the rules ask, and they read the answer and never the text.";
    private const string Passive = "The ability list holds passive abilities as plain rows. A click on one does nothing and the row shows that it is no button.";
    private const string BaseAnswer = "The answer of a base class for a kind that never reaches it. The class that can act has its own answer.";

    // File and member of a refusal without a text, how many of them the member holds, and why nobody reads the line.
    private static readonly (string File, string Member, int Count, string Reason)[] s_silent =
    [
        ("src/Game/Events/PrisonersJoinEventLog.cs", "Accept", 1, Busy + " A dungeon that is gone has no prisoners to free, so the dialog closes first."),
        ("src/Game/Magic/Abilities/Ability.cs", "CanActivate", 1, Passive),
        ("src/Game/Magic/Abilities/Ability.cs", "CanActivateCombat", 1, Passive),
        ("src/Game/Magic/Abilities/ConstructAbility.cs", "CanActivate", 1, BaseAnswer + " A construct ability is on troops only."),
        ("src/Game/Magic/Abilities/Hero.cs", "CanUseItem", 1, "The unit window clears the chosen item whenever the hero changes, so an item that left the game is no longer chosen."),
        ("src/Game/Magic/Abilities/Hero.cs", "CanCastSpell", 1, ButtonHidden + " A hero who prepares a spell greys every other entry of the book."),
        ("src/Game/Magic/Abilities/Hero.cs", "CastSpell", 1, Busy),
        ("src/Game/Magic/Abilities/Hero.cs", "CastCombatSpell", 1, "The spell passed its test a line before, so the start cannot fail for a rule of the game."),
        ("src/Game/Magic/Abilities/Leader.cs", "CanDisband", 1, ButtonHidden + " The unit window has no Disband button for a leader."),
        ("src/Game/Magic/Abilities/SpellCastingAbility.cs", "CanActivate", 1, BaseAnswer + " Only a hero casts."),
        ("src/Game/Magic/Abilities/Troop.cs", "CanCastSpell", 1, BaseAnswer + " Only a hero casts."),
        ("src/Game/Magic/Abilities/Troop.cs", "CanCastSpellInstantly", 1, BaseAnswer + " Only a hero casts."),
        ("src/Game/Magic/Abilities/Troop.cs", "CanDisband", 1, ButtonHidden + " The unit window has no Disband button for a unit of another player."),
        ("src/Game/Magic/GlobalEnchantment.cs", "CanRemove", 1, ButtonHidden + " The Dispel button of the magic window shows only for an enchantment of the seated player."),
        ("src/Game/Magic/Spells/Spell.cs", "CanActivateCombat", 1, ButtonHidden + " The book of a battle asks only inside a battle."),
        ("src/Game/Magic/Spells/Spell.cs", "ActivateWithVerdict", 1, Busy + " Every override of Activate fails through the busy player or through the CanActivate verdict that ActivateSpell passed, except Warp Party, which has its own answer."),
        ("src/Game/Magic/Spells/SpellCaster.cs", "CanCast", 1, WindowCloses),
        ("src/Game/Magic/Spells/WarpParty.cs", "ActivateWithVerdict", 2, Busy + " The second is a hero outside an army, and a hero who casts stands in one."),
        ("src/Game/Session/DiplomaticAction.cs", "Send", 1, Busy),
        ("src/Game/Session/DiplomaticAction.cs", "Accept", 1, Busy),
        ("src/Game/Session/DiplomaticAction.cs", "Reject", 1, Busy),
        ("src/Game/Units/UnitSpellCaster.cs", "CanCast", 1, WindowCloses + " The caster of a unit spell is a hero."),
        ("src/Game/World/Structures/Arena.cs", "TrainUnits", 1, Busy),
        ("src/Game/World/Structures/City.cs", "CanLoot", 1, ButtonHidden + " A razed city has no city screen. Only the computer player and the production queue ask."),
        ("src/Game/World/Structures/ProductionControl.cs", "RetryProductionExecution", 1, ButtonHidden + " Execute shows only for the first order while the production waits."),
        ("src/Game/World/Structures/Structure.cs", "CanRebuild", 2, AiOnly + " A rebuild starts from the construction list, which has its own text."),
        ("src/Game/World/Structures/Structure.cs", "CanRaze", 1, ButtonHidden + " The info window hides Raze for a razed structure and for one that cannot be razed."),
        ("src/Game/World/Structures/StructureConstructionControl.cs", "CanConstruct", 1, BaseAnswer + " Every construction control that runs names its resource."),
        ("src/Game/World/Structures/WizardsTower.cs", "Buy", 1, Busy),
    ];

    // A reason that is not a literal or a translated text. Each can still be empty at run time, and each is on purpose.
    private static readonly (string File, string Member, string Reason)[] s_computed =
    [
        ("src/Game/Magic/Spells/HeroArrival.cs", "Allows", "NoRoomText always gives a sentence."),
        ("src/Game/Seats/SeatWorks.cs", "CanBuild", "The text is a constant of SeatText."),
        ("src/Game/Seats/SeatWorks.cs", "Check", "The text is a constant of SeatText."),
        ("src/Game/Seats/SeatWorks.cs", "Check", "The text is a constant of SeatText."),
        ("src/Game/World/Structures/ProductionOrder.cs", "CanExecute", "The waiting note is empty while the control does not wait. The base order is never the head of a queue with a city."),
    ];

    [Fact]
    public void EveryRefusalWithoutATextIsOnTheRegister()
    {
        Dictionary<string, int> found = [with(StringComparer.Ordinal)];
        List<string> computed = [];
        foreach (Creation creation in Creations())
        {
            if (creation.Kind == ArgumentKind.Silent)
            {
                string key = $"{creation.File}|{creation.Member}";
                found[key] = found.GetValueOrDefault(key) + 1;
            }
            else if (creation.Kind == ArgumentKind.Computed)
            {
                computed.Add($"{creation.File}|{creation.Member}");
            }
        }

        Dictionary<string, int> registered = [with(StringComparer.Ordinal)];
        foreach ((string file, string member, int count, string reason) in s_silent)
        {
            Assert.False(string.IsNullOrWhiteSpace(reason), userMessage: $"{file} {member} has no reason.");
            registered[$"{file}|{member}"] = count;
        }

        List<string> problems = [];
        foreach ((string key, int count) in found.OrderBy(static pair => pair.Key, comparer: StringComparer.Ordinal))
        {
            int expected = registered.GetValueOrDefault(key);
            if (count != expected)
            {
                problems.Add($"{key}: {count} refusal(s) without a text, the register has {expected}. Give the refusal a text through AbilityRules.TranslatePortText or put it on the register with its reason.");
            }
        }

        foreach ((string key, int count) in registered.OrderBy(static pair => pair.Key, comparer: StringComparer.Ordinal))
        {
            if (!found.ContainsKey(key))
            {
                problems.Add($"{key}: the register lists {count} refusal(s) that the source no longer has.");
            }
        }

        string[] expectedComputed = [.. s_computed.Select(static entry => $"{entry.File}|{entry.Member}").Order(StringComparer.Ordinal)];
        string[] actualComputed = [.. computed.Order(StringComparer.Ordinal)];
        if (!expectedComputed.SequenceEqual(actualComputed))
        {
            problems.Add($"Refusals with a computed reason differ. Source: {string.Join(", ", value: actualComputed)}. Register: {string.Join(", ", value: expectedComputed)}.");
        }

        Assert.True(problems.Count == 0, userMessage: string.Join(Environment.NewLine, values: problems));
    }

    // The rules read the answer. A text of a verdict goes to a window, a label or a log, and never to a decision.
    [Fact]
    public void NoWindowShowsAnEmptyLineForARefusal()
    {
        List<string> offenders = [];
        foreach ((string file, string[] lines) in SourceFiles())
        {
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if ((line.Contains("ShowMessage(", comparisonType: StringComparison.Ordinal) || line.Contains("ShowWarning(", comparisonType: StringComparison.Ordinal))
                    && (line.Contains("?? \"\"", comparisonType: StringComparison.Ordinal) || line.Contains(".Reason ??", comparisonType: StringComparison.Ordinal)))
                {
                    offenders.Add($"{file}:{i + 1}: {line.Trim()}");
                }
            }
        }

        Assert.True(offenders.Count == 0, userMessage: "A refusal goes to the map through ShowRefusalMessage or ShowRefusalWarning, which show nothing for an empty text:" + Environment.NewLine + string.Join(Environment.NewLine, values: offenders));
    }

    // Every read of the text or the reason of a verdict is on this list, with the file and the number of lines: a window line
    // that passes through ShowRefusalMessage or ShowRefusalWarning, a label that stays empty for no text, or a line of the
    // spell book. A new read fails the test, so a window cannot turn a missing text into an empty line again. This also catches
    // a read through a local first (a verdict text stored and shown on the next line) and a text taken with a null-forgiving
    // operator, because both read the member of a verdict.
    private static readonly (string File, int Count, string Why)[] s_readers =
    [
        ("src/Game/World/Map/GameMap.cs", 1, "RefusalLine is the one place that decides what a window shows for a refusal."),
        ("src/Game/UI/Dialogs/UnitWindow.cs", 1, "The ability click shows a warning only for a text that is not empty."),
        ("src/Game/UI/Dialogs/CityScreen.cs", 1, "A label under the queue head. An empty label is no window."),
        ("src/Game/UI/Dialogs/ProductionScreen.cs", 1, "A label under the queue head. An empty label is no window."),
        ("src/Game/UI/Dialogs/InfoWindow.cs", 2, "Two labels of the info window. An empty label is no window."),
        ("src/Game/UI/Dialogs/SpellBook.cs", 1, "The line of a grey battle entry adds the reason only when there is one."),
        ("src/Game/Seats/SeatTalk.cs", 1, "The receipt of a talk of another program. A refusal without a text gets one of SeatText."),
        ("src/Game/Seats/SeatWorks.cs", 3, "The receipt of a work at a place that another program orders. A refusal without a text gets one of SeatText."),
        ("src/Game/Seats/SeatHeroes.cs", 1, "The receipt of a hero that another program hires. A refusal without a text gets one of SeatText."),
        ("src/Game/Seats/SeatDiplomacy.cs", 1, "The receipt of an offer to another player that another program makes. A refusal without a text gets one of SeatText."),
        ("src/Game/Seats/SeatSpells.cs", 1, "The receipt of a spell that another program casts. A refusal without a text gets one of SeatText."),
    ];

    [Fact]
    public void EveryReadOfTheTextOfAVerdictIsOnTheListOfReaders()
    {
        Regex reader = new(@"\b\w*(?:[Vv]erdict|[Rr]efus(?:al|ed))\w*\??\.(?:Text|Reason)\b|\bCanExecuteProduction\([^)]*\)\??\.Text\b");
        Dictionary<string, int> found = [with(StringComparer.Ordinal)];
        foreach ((string file, string[] lines) in SourceFiles())
        {
            foreach (string line in lines)
            {
                if (!line.TrimStart().StartsWith("//", comparisonType: StringComparison.Ordinal) && reader.IsMatch(line))
                {
                    found[file] = found.GetValueOrDefault(file) + 1;
                }
            }
        }

        string[] problems =
        [
            .. found.Where(pair => s_readers.FirstOrDefault(entry => entry.File == pair.Key).Count != pair.Value).Select(static pair => $"{pair.Key}: {pair.Value} read(s) of the text of a verdict, not on the list or a different number."),
            .. s_readers.Where(entry => !found.ContainsKey(entry.File)).Select(static entry => $"{entry.File}: on the list and no longer reads a text."),
        ];
        Assert.True(problems.Length == 0, userMessage: string.Join(Environment.NewLine, values: problems));
    }

    // A member that returns a Verdict and hands on the answer of a member of the register by a plain call, in a return or in an
    // expression body. The new member shows the silent refusal to a window of its own, so its author looks at the window. A
    // forward through a local (Verdict verdict = Silent(); return verdict;) is not seen: the scan reads one line.
    private static readonly string[] s_forwarders =
    [
        "src/Game/Events/EnterArenaEventLog.cs|Train|TrainUnits",
        "src/Game/Magic/GlobalEnchantment.cs|CanCast|CanActivate",
        "src/Game/Magic/Spells/AnimateHero.cs|CanActivate|CanActivate",
        "src/Game/Magic/Spells/CallHero.cs|CanActivate|CanActivate",
        "src/Game/Magic/Spells/ResurrectHero.cs|CanActivate|CanActivate",
        "src/Game/Seats/SeatSpells.cs|CanCast|CanCastSpellInstantly",
        "src/Game/World/BuildRoadsControl.cs|CanConstruct|CanConstruct",
        "src/Game/World/Structures/TowerConstructionControl.cs|CanConstruct|CanConstruct",
    ];

    [Fact]
    public void EveryMemberThatHandsOnASilentRefusalIsOnTheListOfForwarders()
    {
        HashSet<string> silent = [.. s_silent.Select(static entry => entry.Member)];
        Regex forward = new(@"(?:return|=>)\s+(?:base\.|this\.|[\w.]+\.)?(\w+)\([^;]*\)\s*;");
        List<string> found = [];
        foreach ((string file, string[] lines) in SourceFiles())
        {
            string? current = null;
            foreach (string line in lines)
            {
                Match member = Regex.Match(line, pattern: @"^\s*(?:public|internal|private|protected)\s[^=;]*?\bVerdict\s+(\w+)\s*(?:\(|=>|\{|$)");
                current = member.Success ? member.Groups[1].Value : current;
                Match call = forward.Match(line);
                if (current is not null && call.Success && silent.Contains(call.Groups[1].Value) && (call.Groups[1].Value != current || line.Contains("base.", comparisonType: StringComparison.Ordinal)))
                {
                    found.Add($"{file}|{current}|{call.Groups[1].Value}");
                }
            }
        }

        string[] expected = [.. s_forwarders.Order(StringComparer.Ordinal)];
        string[] actual = [.. found.Order(StringComparer.Ordinal)];
        Assert.True(expected.SequenceEqual(actual), userMessage: $"Forwarders of a silent refusal differ.{Environment.NewLine}Source: {string.Join(", ", value: actual)}{Environment.NewLine}List: {string.Join(", ", value: expected)}");
    }

    [Fact]
    public void TheRegisterNamesEachEntryOnce()
    {
        string[] keys = [.. s_silent.Select(static entry => $"{entry.File}|{entry.Member}")];
        Assert.Equal(keys.Length, keys.Distinct(StringComparer.Ordinal).Count());
        foreach ((string file, string member, int count, string reason) in s_silent)
        {
            Assert.True(count > 0, userMessage: $"{file} {member}");
            Assert.True(reason.Length > 20, userMessage: $"{file} {member}");
        }
    }

    private enum ArgumentKind
    {
        Silent,
        Worded,
        Computed,
    }

    private sealed record Creation(string File, int Line, string Member, ArgumentKind Kind);

    private static IEnumerable<Creation> Creations()
    {
        foreach ((string file, string[] lines) in SourceFiles())
        {
            string text = string.Join('\n', value: lines);
            foreach (Match match in Regex.Matches(text, pattern: @"new\s+(?:Verdict\.)?Refused\s*\("))
            {
                string argument = Argument(text, open: match.Index + match.Length - 1);
                int line = text.AsSpan(0, length: match.Index).Count('\n');
                yield return new Creation(File: file, Line: line + 1, Member: Member(lines, index: line), Kind: Classify(argument));
            }
        }
    }

    private static ArgumentKind Classify(string argument)
    {
        string flat = Regex.Replace(argument.Trim(), pattern: @"\s+", replacement: " ");
        return flat is "" or "null" or "\"\"" or "string.Empty"
            ? ArgumentKind.Silent
            : Regex.IsMatch(flat, pattern: @"^\$?""([^""\\]|\\.)*""$") || flat.Contains("TranslateResourceString(", comparisonType: StringComparison.Ordinal)
                || flat.Contains("TranslatePortText(", comparisonType: StringComparison.Ordinal) || flat.Contains("TranslateAddedRefusal(", comparisonType: StringComparison.Ordinal) || flat.Contains("Format(", comparisonType: StringComparison.Ordinal)
                ? ArgumentKind.Worded
                : ArgumentKind.Computed;
    }

    // The text between the parenthesis at open and its partner. Strings and chars hold no parenthesis that counts.
    private static string Argument(string text, int open)
    {
        int depth = 0;
        bool inString = false;
        for (int i = open; i < text.Length; i++)
        {
            char c = text[i];
            if (inString)
            {
                if (c == '\\')
                {
                    i++;
                }
                else if (c == '"')
                {
                    inString = false;
                }

                continue;
            }

            switch (c)
            {
                case '"':
                    inString = true;
                    break;
                case '(':
                    depth++;
                    break;
                case ')':
                    depth--;
                    if (depth == 0)
                    {
                        return text.Substring(open + 1, length: i - open - 1);
                    }

                    break;
                default:
                    break;
            }
        }

        throw new InvalidOperationException("A refusal has no closing parenthesis.");
    }

    // The method of the creation: the nearest line above that declares a member which returns a Verdict.
    private static string Member(string[] lines, int index)
    {
        for (int i = index; i >= 0 && i > index - 400; i--)
        {
            Match match = Regex.Match(lines[i], pattern: @"^\s*(?:public|internal|private|protected)\s[^=;]*?\bVerdict\s+(\w+)\s*(?:\(|=>|\{|$)");
            if (match.Success)
            {
                return match.Groups[1].Value;
            }
        }

        return "?";
    }

    // The product sources: every .cs file under src, except the test projects, the test helpers, the headless tools and
    // generated output. A path is relative to the repository with forward slashes.
    private static IEnumerable<(string File, string[] Lines)> SourceFiles()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !(File.Exists(Path.Combine(root.FullName, "Directory.Build.props")) && Directory.Exists(Path.Combine(root.FullName, "src"))))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        string source = Path.Combine(root.FullName, "src");
        foreach (string path in Directory.EnumerateFiles(source, searchPattern: "*.cs", searchOption: SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(root.FullName, path).Replace('\\', '/');
            string[] parts = relative.Split('/');
            if (parts.Any(static part => part is "bin" or "obj")
                || parts[1].EndsWith(".Tests", comparisonType: StringComparison.Ordinal) || parts[1] is "Testing" or "Headless")
            {
                continue;
            }

            yield return (relative, File.ReadAllText(path).Replace("\r\n", "\n", comparisonType: StringComparison.Ordinal).Split('\n'));
        }
    }
}
