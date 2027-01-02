using Aow.Rtl.Localize;

namespace Aow.Game.Text;

[PortTexts]
internal static class PortText
{
    internal const string ExitToDesktop = "Exit to Desktop";
    internal const string Website = "Website";
    internal const string Description = "Description";
    internal const string Spheres = "Spheres";
    internal const string Decrease = "Decrease";
    internal const string Increase = "Increase";
    internal const string PreviousGroundItems = "Shows the previous items on the ground.";
    internal const string NextGroundItems = "Shows the next items on the ground.";

    // VideoDialog, a whole scale and its effective picture, with an optional Current suffix.
    internal const string VideoScale = "%0:dx (%1:dx%2:d)";
    internal const string VideoScaleCurrent = "%0:dx (%1:dx%2:d) (%3:s)";
    internal const string LargeTitleScreen = "Large Title Screen";

    // GameCommands, the menu bar of macOS and iPadOS. The translations are the words that the system uses.
    internal const string MenuFile = "File";
    internal const string MenuEdit = "Edit";
    internal const string MenuView = "View";
    internal const string MenuOpen = "Open...";
    internal const string MenuSave = "Save...";
    internal const string MenuPaste = "Paste";

    // Its translation is the name of the language in the language itself.
    internal const string LanguageName = "English";
    internal const string Language = "Language";

    // GamePlayDialog, after the player picked another language.
    internal const string LanguageNextStart = "The new language starts with the next start of the game.";

    // LanguageFiles, for the player at the start. The log has the whole path and the reason.
    internal const string LanguageFileBroken = "The language file %0:s has an error in line %1:s and is not used. Texts without another translation appear in English.";
    internal const string LanguageFileNotRead = "The language file %0:s cannot be read. Texts without another translation appear in English.";
    internal const string LanguageWithoutFiles = "The game finds no readable files of the language %0:s in the folder %1:s. The texts appear in English.";
    internal const string LanguageFileElsewhere = "The language file %0:s is in the folder of the language %1:s, but it says that it is for the language %2:s. The game uses it.";

    // DroppedObjectReport, the list of what a load went on without.
    internal static PluralText DroppedObjects { get; } = new("The game loaded with 1 object that could not be read:", Plural: "The game loaded with %0:d objects that could not be read:");

    // The class, the place in the file and the reason.
    internal const string DroppedObjectLine = "%0:s at %1:s: %2:s";
    internal const string MoreDroppedObjects = "... and %0:d more.";
    internal const string FullDroppedList = "The full list is in openaow.log.";

    // CustomImageLibrary, a picture file in a folder of the player.
    internal const string PicturesNotLoaded = "Error loading: %0:s";

    // FileDialogWindow and the start of a campaign. The name of the file is the next line.
    internal const string FileNotOpened = "The open did not read the file.";
    internal const string SaveNameRefused = "The save name needs a letter or digit and must stay inside the shown folder.";

    // FileDialogWindow, a save that can replace a file the player does not see. The name is the next line.
    internal const string SaveFolderUnreadable = "The game is not allowed to read this folder, so nothing was saved there. Pick another folder.";
    internal const string SaveNameUnreadable = "Something here has this name already, and the game is not allowed to read it. Pick another name.";

    // FileDialogWindow, the button that deletes the selected save, and the question that names it.
    internal const string DeleteSave = "Delete";
    internal const string DeleteSaveTitle = "Delete a save";
    internal const string DeleteSaveQuestion = "Delete the save %0:s?";

    // The record of the failure makes this sentence from the error of FactionSelectionWindow.
    internal const string NoHumanPlayer = "The program failed to read the file: The first campaign scenario has no human player.";

    // GameEngine gives these two to the record of a load.
    internal const string CampaignWithoutMap = "The campaign holds no map.";
    internal const string CampaignMapRefused = "The campaign map document was refused.";

    // The offline parts of the port (platform.md section 9).
    internal const string NetworkPlayNotAvailable = "Network play is not available in this version.";
    internal const string EmailNotAvailable = "Sending games by e-mail (SMTP) is not available in this version.";

    // Pop3Dialog, the turn files of an e-mail game.
    internal const string AttachmentFolder = "Check E-mail reads turn files only from a folder inside the user directory %0:s. In the e-mail settings, set the attachment directory to a folder there, for example Attachments, and let your mail program save turn attachments into that folder.";
    internal const string AttachmentFolderClosed = "Check E-mail reads turn files only from a folder inside the folder of the game. In the e-mail settings, set the attachment directory to a folder there, for example Attachments, and let your mail program save turn attachments into that folder.";
    internal const string AttachmentDirectoryClosed = "Attachment directory: a folder inside the folder of the game.";
    internal const string KeptTurnFile = "Check E-mail did not finish moving the turn file. The copy is still at %0:s.";
    internal const string KeptTurnClosed = "Check E-mail did not finish moving the turn file. The copy is still in the folder of the game.";
    internal const string StagedCopyExists = "Check E-mail skipped %0:s because an earlier copy is still at %1:s. Move that file out of EmailIn to receive %0:s.";
    internal const string StagedCopyClosed = "Check E-mail skipped a turn file because an earlier copy is still in EmailIn. Move that file out of EmailIn to receive the turn.";

    // EmailGameControl, the list egames.pfs at the start.
    internal const string EmailIndexUnread = "The list of your e-mail games cannot be read: %0:s. The game does not write over this file, so it forgets e-mail games that you start now. Make the file readable and start the game again.";
    internal const string EmailIndexUnreadClosed = "The list of your e-mail games cannot be read. The game does not write over this file, so it forgets e-mail games that you start now. Make the file readable and start the game again.";
    internal const string EmailIndexWithoutSettings = "The list of your e-mail games was not loaded, because the settings file cannot be read: %0:s. The game does not write over this list, so it forgets e-mail games that you start now.";
    internal const string EmailIndexWithoutSettingsClosed = "The list of your e-mail games was not loaded, because the settings file cannot be read. The game does not write over this list, so it forgets e-mail games that you start now.";
    internal const string EmailIndexForeign = "The list of your e-mail games comes from another installation of the game, so it starts empty. The old list is at %0:s.";
    internal const string EmailIndexForeignClosed = "The list of your e-mail games comes from another installation of the game, so it starts empty.";
    internal const string EmailIndexDamaged = "The list of your e-mail games is damaged or comes from another installation of the game, so it starts empty. The old list is at %0:s.";
    internal const string EmailIndexDamagedClosed = "The list of your e-mail games is damaged or comes from another installation of the game, so it starts empty.";
    internal const string EmailIndexNotWritten = "The list of your e-mail games cannot be written: %0:s. The game tries it again at the next change and at the exit. If that fails too, it forgets the e-mail games that you started in this run.";
    internal const string EmailIndexNotWrittenClosed = "The list of your e-mail games cannot be written. The game tries it again at the next change and at the exit. If that fails too, it forgets the e-mail games that you started in this run.";

    // The files of the folder User and the scenario sets. The last value is a whole sentence with the reason.
    internal const string ScenarioSetNotLoaded = "The scenario set %0:s was not loaded: %1:s";
    internal const string ScenarioSetNotRead = "The set was not read.";
    internal const string HeroListIncomplete = "The hero list %0:s loaded without %1:d objects. Its file will not be written again.";
    internal const string HeroListNotLoaded = "The hero list %0:s was not loaded: %1:s";
    internal const string HeroListNotWritten = "The hero list %0:s has dropped objects and was not written over its old file.";
    internal const string ItemListIncomplete = "The item list %0:s loaded without %1:d objects. Its file will not be written again.";
    internal const string ItemListNotLoaded = "The item list %0:s was not loaded: %1:s";
    internal const string ItemListNotWritten = "The item list %0:s has dropped objects and was not written over its old file.";
    internal const string ListNotRead = "The list was not read.";

    // Refusals that the original gives no text (issues 666 and 733). They pass AbilityRules.TranslatePortText, which gives no text
    // while GateSwitches.EmulateOriginalBugs is on. They stand on the line of the task bar, so they are short.
    internal const string EnchantmentNoLongerActive = "The enchantment can no longer be chosen";

    // The arena window. A selected unit that left the game cannot be trained, and its slot shows no unit to clear.
    internal const string CannotTrainUnit = "A selected unit can no longer be trained.";

    // The window of a wizard's tower that holds no spell, which shows None for the spell.
    internal const string TowerHasNoSpell = "This tower has no spell for sale.";

    // The unit window. A transporter with units on board cannot be disbanded.
    internal const string TransporterHasUnits = "Unload the transporter first.";

    // The relation window. A message that waits for its answer, and an offer that has its answer or that ran out.
    internal const string MessageSentAlready = "This message has been sent already.";
    internal const string OfferAnsweredAlready = "This offer is no longer open.";

    // The queue of a city. A migration order that no longer fits the city.
    internal const string CityHasRaceAlready = "The city has this race already.";
    internal const string NoCityHasRace = "No own or allied city has this race.";

    // The production window. A shipyard and a place that is razed or under construction have no base income, so Trade
    // produces nothing there.
    internal const string PlaceProducesNoMerchandise = "This place produces no merchandise.";

    // The spell book. A prepared Warp Party finds no hex to put the party on.
    internal const string NoPlaceToWarp = "There is no place to warp the party to.";

    // Texts of the original that it does not look up. The progress of a file in a network game counts in thousands of bytes.
    internal const string ReceivingFile = "Receiving File";
    internal const string TransferringFiles = "Transferring Files...";
    internal const string PleaseWait = "Please Wait";
    internal const string FileProgress = "%0:dk of %1:dk";

    // The information of an ability, with the names of the kinds behind it.
    internal const string DamageTypes = "Damage Types: %0:s";

    // The messages at the start of a round of a battle and at the end of a turn. The value is the race of the player.
    internal const string RaceBeginsRound = "%0:s begin their round.";
    internal const string RaceFinishedTurn = "%0:s finished their turn";

    // The list of a spell or an ability in a battle.
    internal const string FireDamage = "Fire Damage";
    internal const string ColdDamage = "Cold Damage";
    internal const string LightningDamage = "Lightning Damage";
    internal const string MagicDamage = "Magic Damage";
    internal const string PoisonDamage = "Poison Damage";
    internal const string DeathDamage = "Death Damage";
    internal const string HolyDamage = "Holy Damage";
    internal const string PhysicalDamage = "Physical Damage";
    internal const string WallDamage = "Wall Damage";

    // The unit window, a race and the kind of the unit.
    internal const string RaceAndCreature = "%0:s Creature";
    internal const string RaceAndMachine = "%0:s Machine";
    internal const string RaceAndUnit = "%0:s Unit";
    internal const string RaceAndLeader = "%0:s Leader";
    internal const string RaceAndHero = "%0:s Hero";

    // The list of a city. The value is the name of the spell on it.
    internal const string CityEnchantment = "%0:s Enchantment";

    // The event of units that join a player. The values are their number and the name of the player.
    internal static PluralText UnitsJoinedForces { get; } = new("A unit joined the forces of %1:s", Plural: "%0:d units joined the forces of %1:s");
    internal static PluralText LiberatedUnitsJoinedForces { get; } = new("After liberation 1 unit joined the forces of %1:s", Plural: "After liberation %0:d units joined the forces of %1:s");

    // TitleScene, the headings of the credits.
    internal const string CreditsProducer = "Producer";
    internal const string CreditsManuals = "Manuals + Translations";
    internal const string CreditsTestManager = "Test Manager";
    internal const string CreditsLeadTester = "Lead Tester";
    internal const string CreditsTesters = "Testers";
    internal const string CreditsEnglishVoice = "%0:s (English)";
    internal const string CreditsGermanVoice = "%0:s (German)";
}
