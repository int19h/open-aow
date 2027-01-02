using System.Collections.Immutable;
using System.Text;
using Aow.Formats.Texts;
using Aow.Game.Magic.Abilities;
using Aow.Game.Text;
using Aow.ModTool.Texts;
using Aow.Rtl.Localize;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>Issue 536, texts with a number in them and whole sentences in place of joined words (docs/specs/texts.md section 2, deviations.md section 374).</summary>
public sealed class PluralTextTests(ITestOutputHelper output)
{
    private const string ThreeForms = "nplurals=3; plural=(n%10==1 && n%100!=11 ? 0 : n%10>=2 && n%10<=4 && (n%100<10 || n%100>=20) ? 1 : 2);";
    private static readonly string[] s_portLanguages = ["de", "fr", "it", "es"];

    [Theory]
    [InlineData(ThreeForms, "0:2 1:0 2:1 5:2 11:2 12:2 21:0 22:1 111:2")]
    [InlineData("nplurals=2; plural=(n != 1);", "0:1 1:0 2:1 21:1 -1:1")]
    [InlineData("nplurals=2; plural=n>1;", "0:0 1:0 2:1")]
    [InlineData("nplurals=1; plural=0;", "0:0 1:0 2:0")]
    [InlineData("nplurals = 2 ; plural = !(n == 1)", "0:1 1:0 2:1")]
    [InlineData("nplurals=6; plural=(n==0 ? 0 : n==1 ? 1 : n==2 ? 2 : n%100>=3 && n%100<=10 ? 3 : n%100>=11 ? 4 : 5);", "0:0 1:1 2:2 3:3 11:4 100:5")]
    [InlineData("nplurals=4; plural=(n + 2 * 3 - 6) / 1 % 4;", "1:1 4:0 7:3")]
    public void RuleGivesTheFormOfANumber(string text, string expected)
    {
        PluralRule rule = PluralRule.Read(text)!;
        Assert.Equal(expected, string.Join(' ', values: expected.Split(' ').Select(pair => long.Parse(pair.Split(':')[0])).Select(number => $"{number}:{rule.FormOf(number)}")));
        Assert.Equal(rule.FormsCount - 1, rule.FormOf(null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("nplurals=INTEGER; plural=EXPRESSION;")]
    [InlineData("nplurals=2;")]
    [InlineData("plural=0;")]
    [InlineData("nplurals=0; plural=0;")]
    [InlineData("nplurals=11; plural=0;")]
    [InlineData("nplurals=2; plural=n;")]
    [InlineData("nplurals=2; plural=10/n;")]
    [InlineData("nplurals=2; plural=(n != 1;")]
    [InlineData("nplurals=2; plural=n != 1 2;")]
    [InlineData("nplurals=2; plural=m != 1;")]
    [InlineData("nplurals=2; plural=n*9223372036854775807 > 1;")]
    [InlineData("nplurals=2; plural=n ? 1;")]
    [InlineData("nplurals=2; plural=-1;")]
    public void RuleWithAMistakeIsNone(string text) => Assert.Null(PluralRule.Read(text));

    [Fact]
    public void RuleOfAVeryDeepTextIsNone() => Assert.Null(PluralRule.Read($"nplurals=1; plural={new string('(', count: 100_000)}0"));

    /// <summary>
    /// A value of a rule is <c>!</c> with a value, n, a number or a rule in parentheses. This is the grammar of GNU gettext
    /// (gettext-runtime/intl/plural.y, the rule <c>exp</c>), and it has no sign in front of a value.
    /// </summary>
    [Theory]
    [InlineData("nplurals=2; plural=(n>-1 ? 0 : 1);")]
    [InlineData("nplurals=2; plural=(n*-1<0);")]
    [InlineData("nplurals=2; plural=(n>+1);")]
    public void RuleHasNoSignInFrontOfAValue(string text) => Assert.Null(PluralRule.Read(text));

    [Fact]
    public void RuleOfTheLanguageChoosesBetweenTwoSingleTranslations()
    {
        MldDictionary dictionary = FormListLanguage780Tests.SampleDictionary(("%s ship", "%s Schiff"), ("%s ships", "%s Schiffe"));
        Assert.Equal("%s Schiffe", Ships(new([], next: new([]), tag: "de"), count: 0, dictionary: dictionary));
        Assert.Equal("%s ships", Ships(new([], next: new([]), tag: "fr"), count: 0));

        TextEntry[] singles = [Single("%s ship", translation: "%s a"), Single("%s ships", translation: "%s b"), Single("1 crew", translation: "1 c"), Single("%s crews", translation: "%s d")];
        Assert.Equal("%s a|%s a|%s b|%s b", Texts("fr", 0, 1, 2, null));
        Assert.Equal("%s b|%s a|%s b|%s b", Texts("de", 0, 1, 2, null));
        Assert.Equal("%s b|%s a|%s b|%s a", Texts("ru", 0, 1, 5, 21));

        // The header of the file comes before the rule that the game knows. In the last rule 1 has the second form.
        singles = [.. singles.Select(entry => entry with { PluralRule = PluralRule.Read(ThreeForms) })];
        Assert.Equal("%s b|%s a|%s b|%s a", Texts("x-test", 0, 1, 5, 21));
        singles = [.. singles.Select(entry => entry with { PluralRule = PluralRule.Read("nplurals=3; plural=(n==0 ? 0 : n==1 ? 1 : 2);") })];
        Assert.Equal("%s b|%s a|%s b|%s b", Texts("x-test", 0, 1, 2, null));

        // A text without the number is for 1 alone.
        Assert.Equal("1 c", new TextCatalog(singles, tag: "fr").Plural("1 crew", plural: "%s crews", count: 1, place: new("ResStr")));
        singles = [.. singles.Select(entry => entry with { PluralRule = null })];
        Assert.Equal("%s d", new TextCatalog(singles, tag: "fr").Plural("1 crew", plural: "%s crews", count: 0, place: new("ResStr")));

        string Texts(string tag, params long?[] counts) => string.Join('|', values: counts.Select(count => Ships(new(singles, tag: tag), count)));

        static string Ships(TextCatalog catalog, long? count, MldDictionary? dictionary = null) => catalog.Plural("%s ship", plural: "%s ships", count: count, place: new("ResStr"), dictionary: dictionary);

        static TextEntry Single(string text, string translation) => new(text, Translation: translation, References: ["ResStr"], Flags: []);
    }

    /// <summary>No entry of the port has forms for this text in French or German, so the two rows of the original serve it.</summary>
    [InstalledFact]
    public void ZeroTurnsLeftFollowTheLanguage()
    {
        foreach ((GameSettings.Language language, string expected) in new[] { (GameSettings.Language.French, "0 tour restant"), (GameSettings.Language.German, "0 Runden übrig"), (GameSettings.Language.English, "0 turns left") })
        {
            WindowLayoutCheck.Boot(640, 480, language: language, body: (form, _) => Assert.Equal(expected, DurationText.FormatTurnsLeftString(form.UI.Engine, turns: 0)));
        }
    }

    [Fact]
    public void GameKnowsTheRulesOfManyLanguages()
    {
        Assert.Equal(3, PluralRule.Of("ru")!.FormsCount);
        Assert.Equal(0, PluralRule.Of("pt_BR")!.FormOf(0));
        Assert.Equal(1, PluralRule.Of("pt-PT")!.FormOf(0));
        Assert.Equal(1, PluralRule.Of("jbo")!.FormsCount);
        Assert.Null(PluralRule.Of("x-test"));
    }

    [Fact]
    public void FormsComeBeforeSingleTranslationsAndThoseBeforeTheDictionary()
    {
        MldDictionary dictionary = FormListLanguage780Tests.SampleDictionary(("%s ship", "%s Schiff"), ("%s ships", "%s Schiffe"));
        TextPlace place = new("ResStr");
        TextCatalog original = new([], next: new([]));
        Assert.Equal("%s Schiff", original.Plural("%s ship", plural: "%s ships", count: 1, place: place, dictionary: dictionary));
        Assert.Equal("%s Schiffe", original.Plural("%s ship", plural: "%s ships", count: 2, place: place, dictionary: dictionary));
        Assert.Equal("%s Schiffe", original.Plural("%s ship", plural: "%s ships", count: null, place: place, dictionary: dictionary));
        Assert.Equal("%s ships", new TextCatalog([]).Plural("%s ship", plural: "%s ships", count: -1, place: place));

        TextEntry one = new("%s ship", Translation: "%s navo", References: ["ResStr"], Flags: []);
        TextEntry many = new("%s ships", Translation: "%s navoj", References: ["ResStr"], Flags: []);
        TextCatalog single = new([one, many], tag: "fr");
        Assert.Equal("%s navo", single.Plural("%s ship", plural: "%s ships", count: 1, place: place, dictionary: dictionary));
        Assert.Equal("%s navoj", single.Plural("%s ship", plural: "%s ships", count: 5, place: place, dictionary: dictionary));

        TextEntry forms = new("%s ship", Translation: "", References: ["ResStr"], Flags: [], Plural: "%s ships", PluralTranslations: ["%s a", "%s b", " "], PluralRule: PluralRule.Read(ThreeForms));
        TextCatalog withForms = new([forms, one, many], tag: "fr");
        Assert.Equal("%s a", withForms.Plural("%s ship", plural: "%s ships", count: 21, place: place, dictionary: dictionary));
        Assert.Equal("%s b", withForms.Plural("%s ship", plural: "%s ships", count: 2, place: place, dictionary: dictionary));
        Assert.Equal("%s navoj", withForms.Plural("%s ship", plural: "%s ships", count: 5, place: place, dictionary: dictionary));
        Assert.Equal("%s navo", withForms.Translate("%s ship", place: place));

        // An unfinished entry is none. A file with codes answers too.
        Assert.Equal("%s ships", new TextCatalog([forms with { Flags = ["fuzzy"] }]).Plural("%s ship", plural: "%s ships", count: 2, place: place));
        TextEntry published = forms with { Text = TextCode.Of("%s ship"), Plural = TextCode.Of("%s ships"), IsCode = true };
        Assert.Equal("%s b", new TextCatalog([published]).Plural("%s ship", plural: "%s ships", count: 2, place: place));

        // Without a rule in the file the language has its own, and an unknown language has one and many.
        TextEntry withoutRule = forms with { PluralRule = null, PluralTranslations = ["%s a", "%s b"] };
        Assert.Equal("%s a", new TextCatalog([withoutRule], tag: "fr").Plural("%s ship", plural: "%s ships", count: 0, place: place));
        Assert.Equal("%s b", new TextCatalog([withoutRule], tag: "x-test").Plural("%s ship", plural: "%s ships", count: 0, place: place));
    }

    /// <summary>The names are invented. The rule is the one of Croatian.</summary>
    [InstalledFact]
    public void LanguageWithThreeFormsShowsTheRightOneInTheGame()
    {
        ImmutableArray<(int Count, string Turns)> expected = [(1, "jos 1 krug"), (2, "jos 2 kruga"), (5, "jos 5 krugova"), (21, "jos 21 krug"), (0, "jos 0 krugova")];
        foreach (string header in new[] { $"\"Plural-Forms: {ThreeForms}\\n\"\n", "", "\"Plural-Forms: nplurals=3; plural=n;\\n\"\n" })
        {
            WindowLayoutCheck.Boot(640, 480, prepare: (userDirectory, settings) =>
            {
                string folder = Path.Combine(userDirectory, "Text", "hr");
                _ = Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "one.po"), contents: $"""
                    msgid ""
                    msgstr ""
                    "Language: hr\n"
                    {header}
                    #: ResStr
                    msgid "%s turn left"
                    msgid_plural "%s turns left"
                    msgstr[0] "jos %s krug"
                    msgstr[1] "jos %s kruga"
                    msgstr[2] "jos %s krugova"

                    #: OpenAoW/PortText.UnitsJoinedForces
                    msgid "A unit joined the forces of %1:s"
                    msgid_plural "%0:d units joined the forces of %1:s"
                    msgstr[0] "%1:s: %0:d jedinica"
                    msgstr[1] "%1:s: %0:d jedinice"
                    msgstr[2] "%1:s: %0:d jedinica vise"

                    """);
                settings.Write(LocalizationRuntime.LanguageTagKey, value: "hr");
            }, body: (form, _) =>
            {
                Assert.Equal(expected.Select(pair => pair.Turns), actual: expected.Select(pair => DurationText.FormatTurnsLeftString(form.UI.Engine, turns: pair.Count)));
                Assert.Equal("Julia: 21 jedinica", PortMessage.FormatPlural(PortText.UnitsJoinedForces, count: 21, arguments: [21, "Julia"]));
                Assert.Equal("Julia: 3 jedinice", PortMessage.FormatPlural(PortText.UnitsJoinedForces, count: 3, arguments: [3, "Julia"]));

                // No entry has forms for the days, so they are English.
                Assert.Equal("2 days left", DurationText.FormatDaysLeftString(form.UI.Engine, days: 2));
            });
        }
    }

    [Fact]
    public void FileWithoutAUsableRuleGetsALine()
    {
        Assert.Null(LanguageFiles.PluralRuleFault("", hasForms: false, tag: "hr"));
        Assert.Null(LanguageFiles.PluralRuleFault(ThreeForms, hasForms: true, tag: "x-test"));
        Assert.StartsWith("Its header has no line Plural-Forms. The game uses the rule that it knows for the language hr: nplurals=3;", LanguageFiles.PluralRuleFault(null, hasForms: true, tag: "hr"));
        Assert.StartsWith("The line Plural-Forms of its header has a mistake: plural=7. The game does not know the rule of the language x-test", LanguageFiles.PluralRuleFault("plural=7", hasForms: true, tag: "x-test"));
    }

    /// <summary>The sentences that were joined words, and the repaired ones, in the five languages.</summary>
    [InstalledFact]
    public void FiveLanguagesShowTheWholeSentences()
    {
        foreach ((GameSettings.Language language, string[] expected) in s_sentences)
        {
            WindowLayoutCheck.Boot(640, 480, language: language, body: (form, _) =>
            {
                string[] shown = Sentences(form.UI.Engine);
                output.WriteLine($"{language}\n{string.Join('\n', values: shown)}\n");
                Assert.Equal(expected, shown);
            });
        }
    }

    private static string[] Sentences(GameEngine engine)
    {
        string elves = engine.TranslateResourceString("Elves");
        string orc = engine.TranslateResourceString("Orc");
        return
        [
            PortMessage.Format(PortText.RaceBeginsRound, arguments: [elves]),
            PortMessage.Format(PortText.RaceFinishedTurn, arguments: [elves]),
            string.Join(", ", values: new[] { PortText.FireDamage, PortText.ColdDamage, PortText.LightningDamage, PortText.MagicDamage, PortText.PoisonDamage, PortText.DeathDamage, PortText.HolyDamage, PortText.PhysicalDamage, PortText.WallDamage }.Select(PortMessage.Translate)),
            string.Join(", ", values: new[] { PortText.RaceAndCreature, PortText.RaceAndMachine, PortText.RaceAndUnit, PortText.RaceAndLeader, PortText.RaceAndHero }.Select(format => PortMessage.Format(format, arguments: [orc]))),
            PortMessage.Format(PortText.CityEnchantment, arguments: [engine.TranslateResourceString(GameText.GoldRushText)]),
            Both(count => PortMessage.FormatPlural(PortText.UnitsJoinedForces, count: count, arguments: [count, "Julia"])),
            Both(count => PortMessage.FormatPlural(PortText.LiberatedUnitsJoinedForces, count: count, arguments: [count, "Julia"])),
            Both(count => Filled(GameText.SpellsSuccessfullyDispelledFormat, count, arguments: [$"{count}"])),
            Both(count => Filled(new("%s in %d day(s)"), count, arguments: ["X", count])),
            Both(count => DurationText.FormatTurnsLeftString(engine, turns: count)),
            Both(count => Filled(GameText.DurationCombatTurnFormat, count, arguments: ["1", $"{count}"])),
            Both(count => Filled(GameText.DurationDaysFormat, count, arguments: ["1", $"{count}"])),
            Both(count => Filled(new("Transport (%s units)"), count, arguments: [$"{count}"])),
            Both(count => Filled(new("%s Crop Fields"), count, arguments: [$"{count}"])),
            Both(count => Filled(new("%s minutes"), count, arguments: [$"{count}"])),
            string.Join(", ", values: new[] { "%s leader", "Build %s", "Game type: %s", "Next Player: %s", "Recipient: %s", "Summoning %s", "Turn mode: %s" }.Select(format => AbilityRules.Format(engine.TranslateResourceString(format), arguments: ["X"]))),
        ];

        string Filled(PluralText text, int count, ReadOnlySpan<FormatArg> arguments) => AbilityRules.Format(engine.TranslatePlural(text, count), arguments: arguments);

        static string Both(Func<int, string> text) => $"{text(1)} | {text(2)}";
    }

    private static readonly ImmutableArray<(GameSettings.Language Language, string[] Texts)> s_sentences =
    [
        (GameSettings.Language.English,
        [
            "Elves begin their round.", "Elves finished their turn",
            "Fire Damage, Cold Damage, Lightning Damage, Magic Damage, Poison Damage, Death Damage, Holy Damage, Physical Damage, Wall Damage",
            "Orc Creature, Orc Machine, Orc Unit, Orc Leader, Orc Hero", "Gold Rush Enchantment",
            "A unit joined the forces of Julia | 2 units joined the forces of Julia", "After liberation 1 unit joined the forces of Julia | After liberation 2 units joined the forces of Julia",
            "1 spell(s) dispelled | 2 spell(s) dispelled", "X in 1 day(s) | X in 2 day(s)", "1 turn left | 2 turns left", "(1/1 turns) | (1/2 turns)", "(1/1 days) | (1/2 days)",
            "Transport (1 units) | Transport (2 units)", "1 Crop Fields | 2 Crop Fields", "1 minutes | 2 minutes",
            "X leader, Build X, Game type: X, Next Player: X, Recipient: X, Summoning X, Turn mode: X",
        ]),
        (GameSettings.Language.German,
        [
            "Elfen beginnen ihre Runde.", "Elfen haben ihre Runde beendet",
            "Feuerschaden, Kälteschaden, Blitzschaden, Magieschaden, Giftschaden, Todesschaden, Heiliger Schaden, Physischer Schaden, Mauerschaden",
            "Kreatur (Ork), Maschine (Ork), Einheit (Ork), Anführer (Ork), Held (Ork)", "Verzauberung: Goldrausch",
            "1 Einheit schloss sich den Truppen von Julia an. | 2 Einheiten schlossen sich den Truppen von Julia an.",
            "1 Einheit schloss sich nach der Befreiung den Truppen von Julia an. | 2 Einheiten schlossen sich nach der Befreiung den Truppen von Julia an.",
            "1 Zauber zerstreut | 2 Zauber zerstreut", "X in 1 Tag | X in 2 Tagen", "1 Runde übrig | 2 Runden übrig", "(1/1 Runde) | (1/2 Runden)", "(1/1 Tag) | (1/2 Tage)",
            "Transport (1 Einheit) | Transport (2 Einheiten)", "1 Feld | 2 Felder", "1 Minute | 2 Minuten",
            "X-Anführer, X bauen, Spielart: X, Nächster Spieler: X, Empfänger: X, X wird herbeigerufen, Rundenmodus: X",
        ]),
        (GameSettings.Language.French,
        [
            "Les Elfes commencent leur tour.", "Les Elfes ont terminé leur tour",
            "Dommages du feu, Dommages du froid, Dommages (foudre), Dommages magiques, Dommages du poison, Dommages (mort), Dommages sacrés, Dommages physiques, Dommages (murs)",
            "Créature, Orc, Machine, Orc, Unité, Orc, Chef, Orc, Héros, Orc", "Enchantement : Ruée vers l'or",
            "1 unité a rejoint les forces dirigées par Julia | 2 unités ont rejoint les forces dirigées par Julia",
            "Après la libération, 1 unité a rejoint les forces dirigées par Julia | Après la libération, 2 unités ont rejoint les forces dirigées par Julia",
            "1 sort dissipé | 2 sorts dissipés", "X dans 1 jour | X dans 2 jours", "1 tour restant | 2 tours restants", "(1/1 tour) | (1/2 tours)", "(1/1 jour) | (1/2 jours)",
            "Transporter (1 unité) | Transporter (2 unités)", "1 champ cultivé | 2 champs cultivés", "1 mn | 2 mn",
            "Chef des X, Construire X, Type de partie : X, Joueur suivant : X, Destinataire : X, Invocation : X, Mode : X",
        ]),
        (GameSettings.Language.Italian,
        [
            "Elfi iniziano il loro round.", "Elfi hanno finito il turno",
            "Danni di fuoco, Danni di freddo, Danni di fulmine, Danni magici, Danni di veleno, Danni di morte, Danni sacri, Danni fisici, Danni alle mura",
            "Creatura (Orco), Macchina (Orco), Unità (Orco), Capo (Orco), Eroe (Orco)", "Incantamento: Caccia all'oro",
            "1 unità si è unita alle forze di Julia | 2 unità si sono unite alle forze di Julia", "Dopo la liberazione, 1 unità si è unita alle forze di Julia | Dopo la liberazione, 2 unità si sono unite alle forze di Julia",
            "1 incantesimo dissolto | 2 incantesimi dissolti", "X tra 1 giorno | X tra 2 giorni", "1 turno rimasto | 2 turni rimasti", "(1/1 turno) | (1/2 turni)", "(1/1 giorno) | (1/2 giorni)",
            "Trasporto (1 unità) | Trasporto (2 unità)", "1 campo coltivato | 2 campi coltivati", "1 minuto | 2 minuti",
            "Capo X, Costruire X, Tipo di partita: X, Prossimo giocatore: X, Destinatario: X, Evocazione X, Modalità turno: X",
        ]),
        (GameSettings.Language.Spanish,
        [
            "Los Elfos inician su turno.", "Los Elfos han acabado su turno",
            "Daños por fuego, Daños por frío, Daños por rayo, Daños mágicos, Daños por veneno, Daños por muerte, Daños sagrados, Daños físicos, Daños a murallas",
            "Criatura (Orco), Máquina (Orco), Unidad (Orco), Líder (Orco), Héroe (Orco)", "Encantamiento: Fiebre del oro",
            "1 unidad se ha unido a las fuerzas de Julia | 2 unidades se han unido a las fuerzas de Julia", "Tras ser liberada, 1 unidad se ha unido a las fuerzas de Julia | Tras ser liberadas, 2 unidades se han unido a las fuerzas de Julia",
            "1 conjuro deshecho | 2 conjuros deshechos", "X en 1 día | X en 2 días", "Queda 1 turno | Quedan 2 turnos", "(1/1 turno) | (1/2 turnos)", "(1/1 día) | (1/2 días)",
            "Carguero (1 unidad) | Carguero (2 unidades)", "1 campo sembrado | 2 campos sembrados", "1 minuto | 2 minutos",
            "Líder X , Construir X, Tipo de partida: X, Jugador siguiente: X, Receptor: X, Invocando X, Modo de turnos: X",
        ]),
    ];

    /// <summary>The label of the unit window and the list of the battle have room for the longest of the new texts.</summary>
    [InstalledFact]
    public void NewTextsFitTheirControls()
    {
        foreach ((GameSettings.Language language, _) in s_sentences)
        {
            WindowLayoutCheck.Boot(640, 480, language: language, body: (form, _) =>
            {
                string[] races = [.. GameTables.RaceNames.Select(form.UI.Engine.TranslateResourceString)];

                // The Italian name of this race is too long for the label with the joined words of the original too.
                string? tooLongRace = language == GameSettings.Language.Italian ? form.UI.Engine.TranslateResourceString("Frostling") : null;
                string[] formats = [PortText.RaceAndCreature, PortText.RaceAndMachine, PortText.RaceAndUnit, PortText.RaceAndLeader, PortText.RaceAndHero];
                string[] kinds = [PortText.FireDamage, PortText.ColdDamage, PortText.LightningDamage, PortText.MagicDamage, PortText.PoisonDamage, PortText.DeathDamage, PortText.HolyDamage, PortText.PhysicalDamage, PortText.WallDamage];
                foreach ((int width, int height) in (ReadOnlySpan<(int, int)>)[(640, 480), .. WindowLayoutCheck.SmallImages])
                {
                    WindowLayoutCheck.Resize(form, width, height);
                    form.UI.UnitWindow.MainWindow.Visible = true;
                    WindowLayoutCheck.Draw(form, pictureName: $"plural-{language}-{width}");
                    Check("unit", room: form.UI.UnitWindow.TypeValueLabel.Window.WinWidth, measure: text => form.UI.UnitWindow.TypeValueLabel.Font.GetTextWidth(text),
                        texts: formats.SelectMany(_ => races, resultSelector: (format, race) => (format, race)).Where(text => text.race != tooLongRace).Select(text => PortMessage.Format(text.format, arguments: [text.race])));
                    form.UI.UnitWindow.MainWindow.Visible = false;
                    Check("list", room: form.UI.CombatUnitInfo.AbilityStatisticsList.WinWidth, measure: text => form.UI.CombatUnitInfo.AbilityStatisticsList.Font.GetTextWidth(text), texts: kinds.Select(PortMessage.Translate));

                    void Check(string control, int room, Func<string, int> measure, IEnumerable<string> texts)
                    {
                        string longest = texts.MaxBy(measure)!;
                        string line = $"{language} {width}x{height} {control}: {longest}, {measure(longest)} of {room}";
                        output.WriteLine(line);
                        Assert.True(measure(longest) <= room, userMessage: line);
                    }
                }
            });
        }
    }

    /// <summary>The export finds the texts with forms by their type, so the game does not ask for one of them without a number.</summary>
    [Fact]
    public void NoTextWithFormsIsASingleTextToo()
    {
        Assert.NotEmpty(CodeTexts.Plurals());
        Assert.Empty(CodeTexts.Plurals().SelectMany(text => new[] { text.Singular, text.Plural }).Intersect(CodeTexts.SingleTexts()));
        Assert.All(CodeTexts.Plurals(), text => Assert.NotEmpty(CodeTexts.Read()[text.Singular]));
    }

    [Fact]
    public void ExportJoinsTheTwoRowsOfATextWithItsOfficialTranslations()
    {
        Dictionary<string, IReadOnlyList<MldEntry>> rows = new() { ["ResStr"] = [Row("%s turn left", spanish: "%s gira"), Row("Shut", spanish: "Cierra"), Row("%s turns left", spanish: "%s giran"), Row("Next Player: %s", spanish: "Jugador")] };
        IReadOnlyList<PlacedText> texts = GameTexts.Collect(rows, asked: [], codeNames: CodeTexts.Read(), codeTexts: new HashSet<string>(), plurals: CodeTexts.Plurals());
        PoEntry[] entries = [.. LanguageExport.From(texts, tag: "ru").Files[1].Document.Entries];
        Assert.Equal(["%s turn left", "Shut", "Next Player: %s"], actual: entries.Select(entry => entry.Text.Text));
        Assert.Equal("%s turns left", entries[0].Text.Plural);
        Assert.Equal<string>(["ResStr", "ResStr/GameText.TurnsLeftFormat"], actual: entries[0].Text.References);
        Assert.Equal<string>(["", "", ""], actual: entries[0].Text.PluralTranslations);

        // The port's own translation stands in the note where it repairs the one of the original.
        Assert.Equal<string>([" es: Queda %s turno / Quedan %s turnos"], actual: entries[0].TextNotes);
        Assert.Equal<string>([" de: Nächster Spieler: %s | es: Jugador"], actual: entries[2].TextNotes);
        Assert.Equal(PluralRule.Of("ru")!.Text, LanguageHeader.Field(LanguageExport.From(texts, tag: "ru").Files[1].Document, name: LanguageHeader.PluralForms));
        Assert.DoesNotContain(texts, filter: text => text.Text == "%s leader");

        static MldEntry Row(string text, string spanish) => new(0, Offset: 0, Native: text, Form: "", Component: "", Translations: new([text, "", "", "", spanish]));
    }

    [Theory]
    [InlineData("%s turn left", "%s turns left", " es: Queda %s turno / Quedan %s turnos")]
    [InlineData("%s turns left", "%s turn left", " es: Queda %s turno / Quedan %s turnos")]
    [InlineData("%s day left", "%s days left", " es: X / ")]
    [InlineData("%s days left", "%s day left", " es:  / X")]
    public void ExportTakesADictionaryWithOneOfTheTwoRows(string row, string askedText, string note)
    {
        Dictionary<string, IReadOnlyList<MldEntry>> rows = new() { ["ResStr"] = [new(0, Offset: 0, Native: row, Form: "", Component: "", Translations: new([row, "", "", "", "X"]))] };
        IReadOnlyList<PlacedText> texts = GameTexts.Collect(rows, asked: [new(askedText, Place: new("ResStr"), Map: null)], codeNames: CodeTexts.Read(), codeTexts: new HashSet<string>(), plurals: CodeTexts.Plurals());
        PoEntry entry = Assert.Single(LanguageExport.From(texts, tag: "de").Files[1].Document.Entries);
        Assert.EndsWith(" left", entry.Text.Text);
        Assert.Contains("s left", entry.Text.Plural);
        Assert.Equal<string>([note], actual: entry.TextNotes);
    }

    private const string OneEntry = "#: ResStr\nmsgid \"%s ship\"\nmsgid_plural \"%s ships\"\n";

    [Theory]
    [InlineData("sv", "%s a|%s b", false)]
    [InlineData("ja", "%s b", false)]
    [InlineData("ru", "%s a|%s b|%s b", true)]
    public void MergeMakesFormsOfTwoSingleTranslations(string tag, string expected, bool isFuzzy)
    {
        LanguageFolder old = Folder($"msgid \"\"\nmsgstr \"\"\n\"Language: {tag}\\n\"\n\n# Mine.\n#: ResStr\nmsgid \"%s ship\"\nmsgstr \"%s a\"\n\n#: ResStr\nmsgid \"%s ships\"\nmsgstr \"%s b\"\n");
        LanguageFolder export = Folder(OneEntry + "msgstr[0] \"\"\nmsgstr[1] \"\"\n");
        foreach (LanguageFolder source in new[] { old, PublicForm.From(old, warnings: []) })
        {
            LanguageFolder merged = LanguageMerge.Merge(source, export).Folder;
            PoEntry entry = Assert.Single(merged.Files[0].Document.Entries);
            Assert.Equal(expected, string.Join('|', values: entry.Translations));
            Assert.Equal(isFuzzy, actual: entry.IsFuzzy);
            Assert.Equal<string>([" Mine."], actual: entry.Notes);
            Assert.Equal(PluralRule.Of(tag)!.Text, LanguageHeader.Field(merged.Files[0].Document, name: LanguageHeader.PluralForms));
            Assert.Equal(merged.Files[0].Document.ToString(), actual: LanguageMerge.Merge(merged, export).Folder.Files[0].Document.ToString());

            // The form for passing on comes back as it was.
            Assert.Equal(merged.Files[0].Document.ToString(), actual: LanguageMerge.Merge(PublicForm.From(merged, warnings: []), export).Folder.Files[0].Document.ToString());
        }
    }

    [Theory]
    [InlineData(true, false, "%s boat", "%s ships")]
    [InlineData(false, true, "%s ship", "%s boats")]
    [InlineData(true, true, "%s boat", "%s boats")]
    public void MergeOfTwoSingleTranslationsKeepsTheEarlierText(bool isFirstChanged, bool isSecondChanged, string expectedText, string expectedPlural)
    {
        static string Changed(bool isChanged, string text) => isChanged ? $"#, fuzzy\n#| msgid \"{text}\"\n" : "";
        LanguageFolder old = Folder($"#: ResStr\n{Changed(isFirstChanged, text: "%s boat")}msgid \"%s ship\"\nmsgstr \"%s a\"\n\n#: ResStr\n{Changed(isSecondChanged, text: "%s boats")}msgid \"%s ships\"\nmsgstr \"%s b\"\n");
        LanguageFolder export = Folder(OneEntry + "msgstr[0] \"\"\nmsgstr[1] \"\"\n");
        LanguageFolder merged = LanguageMerge.Merge(old, export).Folder;
        PoEntry entry = Assert.Single(merged.Files[0].Document.Entries);
        Assert.True(entry.IsFuzzy);
        Assert.Equal(expectedText, entry.PreviousText);
        Assert.Equal(expectedPlural, entry.PreviousPlural);
        Assert.Equal(merged.Files[0].Document.ToString(), actual: LanguageMerge.Merge(merged, export).Folder.Files[0].Document.ToString());
    }

    [Fact]
    public void MergePutsTheTextForOneAtItsForm()
    {
        LanguageFolder old = Folder("msgid \"\"\nmsgstr \"\"\n\"Plural-Forms: nplurals=3; plural=(n==0 ? 0 : n==1 ? 1 : 2);\\n\"\n\n#: ResStr\nmsgid \"%s ship\"\nmsgstr \"%s a\"\n\n#: ResStr\nmsgid \"%s ships\"\nmsgstr \"%s b\"\n");
        PoEntry entry = Assert.Single(LanguageMerge.Merge(old, export: Folder(OneEntry + "msgstr[0] \"\"\nmsgstr[1] \"\"\n")).Folder.Files[0].Document.Entries);
        Assert.Equal<string>(["%s b", "%s a", "%s b"], actual: entry.Translations);
    }

    [Fact]
    public void MergeWithOneOfTheTwoTranslationsIsToCheck()
    {
        LanguageFolder old = Folder("#: ResStr\nmsgid \"%s ships\"\nmsgstr \"%s b\"\n");
        PoEntry entry = Assert.Single(LanguageMerge.Merge(old, export: Folder(OneEntry + "msgstr[0] \"\"\nmsgstr[1] \"\"\n")).Folder.Files[0].Document.Entries);
        Assert.True(entry.IsFuzzy);
        Assert.Equal<string>(["%s b", "%s b"], actual: entry.Translations);
    }

    [Fact]
    public void CheckNamesAMissingRuleAndFormsThatDoNotFitIt()
    {
        string header = $"msgid \"\"\nmsgstr \"\"\n\"Language: hr\\n\"\n\"Plural-Forms: {ThreeForms}\\n\"\n\n";
        Assert.Empty(Mistakes(header + OneEntry + "msgstr[0] \"%s a\"\nmsgstr[1] \"%s b\"\nmsgstr[2] \"%s c\"\n"));
        Assert.Equal<string>(["1.po, line 7: the entry has 2 forms, and the language has 3."], actual: Mistakes(header + OneEntry + "msgstr[0] \"%s a\"\nmsgstr[1] \"%s b\"\n")[LanguageCheck.Mistake.PluralForms]);
        Assert.Equal<string>(["1.po, line 7: a form is empty."], actual: Mistakes(header + OneEntry + "msgstr[0] \"%s a\"\nmsgstr[1] \"%s b\"\nmsgstr[2] \"\"\n")[LanguageCheck.Mistake.PluralForms]);
        Assert.StartsWith("1.po: Its header has no line Plural-Forms.", actualString: Assert.Single(Mistakes(OneEntry + "msgstr[0] \"%s a\"\nmsgstr[1] \"%s b\"\n")[LanguageCheck.Mistake.PluralForms]));

        // The first form of this language also serves 21.
        string one = "#: ResStr\nmsgid \"1 ship\"\nmsgid_plural \"%s ships\"\nmsgstr[0] \"1 a\"\nmsgstr[1] \"%s b\"\n";
        Assert.Equal<string>(["1.po, line 7: 1 ship -> 1 a"], actual: Assert.Single(Mistakes(header + one + "msgstr[2] \"%s c\"\n")).Value);
        Assert.Empty(Mistakes("msgid \"\"\nmsgstr \"\"\n\"Plural-Forms: nplurals=2; plural=(n != 1);\\n\"\n\n" + one));

        static IReadOnlyDictionary<LanguageCheck.Mistake, List<string>> Mistakes(string text)
        {
            DirectoryInfo directory = Directory.CreateTempSubdirectory("openaow-p536h-");
            try
            {
                File.WriteAllText(Path.Combine(directory.FullName, "1.po"), contents: text);
                return LanguageCheck.Files(directory.FullName).Mistakes;
            }
            finally
            {
                directory.Delete(recursive: true);
            }
        }
    }

    [Fact]
    public void CheckAgainstTheGameTakesFormsAndTwoSingleTranslations()
    {
        LanguageFolder export = Folder(OneEntry + "msgstr[0] \"\"\nmsgstr[1] \"\"\n");
        Assert.Equal(["ResStr: %s ship"], actual: Missing("#: ResStr\nmsgid \"%s ships\"\nmsgstr \"%s b\"\n"));
        Assert.Empty(Missing("#: ResStr\nmsgid \"%s ship\"\nmsgstr \"%s a\"\n\n#: ResStr\nmsgid \"%s ships\"\nmsgstr \"%s b\"\n"));
        Assert.Empty(Missing("msgid \"\"\nmsgstr \"\"\n\"Plural-Forms: nplurals=1; plural=0;\\n\"\n\n" + OneEntry + "msgstr[0] \"%s a\"\n"));

        List<string> Missing(string text)
        {
            DirectoryInfo directory = Directory.CreateTempSubdirectory("openaow-p536h-");
            try
            {
                File.WriteAllText(Path.Combine(directory.FullName, "1.po"), contents: text);
                LanguageCheck check = LanguageCheck.ReadForGame(directory.FullName);
                List<string> missing = [];
                check.CheckGame(export, missing);
                Assert.Empty(check.Mistakes);
                return missing;
            }
            finally
            {
                directory.Delete(recursive: true);
            }
        }
    }

    /// <summary>A repair stands in the languages that need it, so the tool does not show it as a text of the port.</summary>
    [Fact]
    public void RepairsHaveNoOtherPlaceThanTheCode()
    {
        HashSet<string> texts = [.. CodeTexts.Plurals().Select(text => text.Singular), .. CodeTexts.SingleTexts()];
        foreach (string tag in s_portLanguages)
        {
            TextEntry[] repairs = [.. EmbeddedTexts.Entries(tag).Where(GameTexts.IsRepair)];
            Assert.NotEmpty(repairs);
            Assert.All(repairs, entry => Assert.Contains(entry.Text, collection: texts));
        }
    }

    private static LanguageFolder Folder(string text)
    {
        using MemoryStream stream = new(Encoding.UTF8.GetBytes(text));
        return new([new LanguageFile("1.po", document: PoFile.ReadComplete(stream, file: "1.po").Document!)]);
    }
}
