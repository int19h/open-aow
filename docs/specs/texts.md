# The texts of a language

The game shows its texts in the language of the settings. The five languages of the original come with the game. Any
other language is a folder of text files. This page is for the person who translates the game, and it is the
specification of the lookup. `localization.md` describes the dictionaries of the original.

## 1. Add a language

1. Make a folder with the tag of the language in the folder `Text` of the user directory, and put the PO files into it.
2. Start the game and open a map. Open the settings menu, choose the settings of the game and pick the language in the
   row "Language". The button "OK" saves the choice, and a message says that the new language starts with the next
   start of the game.
3. Start the game again. It now speaks the new language.

The running game keeps its language until it ends.

The user directory is where the game keeps its saves:

| platform | folder of the language `xy` |
|---|---|
| Windows | `%LOCALAPPDATA%\OpenAoW\Text\xy` |
| Linux | `$XDG_DATA_HOME/openaow/Text/xy`, by default `.local/share/openaow/Text/xy` in the home directory |
| macOS | `Library/Application Support/OpenAoW/Text/xy` in the home directory |
| iPhone and iPad | `Text/xy` in the folder of the app. Open the Files app, then On My iPhone or On My iPad, then OpenAoW, then Text |
| Android | `Android/data/io.github.int19h.openaow/files/user/Text/xy` on the shared storage. This is the folder `user` of the app, and a computer reaches it over USB |

On a phone or a tablet the first start makes the empty folder `Text`, so the player sees where a language goes. It
changes nothing until it holds a language.

The same folder `Text` in the folder of the installed game works too. A file of the user directory hides a file with
the same name there. The game reads the list of the installed folder once, when it starts.

The tag is the usual short name of a language, such as `nl`, `pt-BR` or `jbo`. It has letters, digits, `-` and `_`, it
starts with a letter, and it has at most 35 characters. A folder with another name is no language.

The files have any names with the ending `.po`. One file is enough, and a translator is free to use several. The game
reads them in the order of their names. When two files translate the same text for the same place, the later file wins.

## 2. The format

The files are PO files, the format of GNU gettext, so the usual translation programs open them. They are UTF-8.

```
# A note of the translator.
#. A note about the text.
#: AoW/TIWindow/Close
msgctxt "the income window"
msgid "Close"
msgstr "Sluiten"
```

| line | meaning |
|---|---|
| `#` and `#.` | notes. The game does not read them |
| `#:` | the places of the text, with blanks between them (section 3). An entry has any number of these lines |
| `#,` | flags. An entry with the flag `fuzzy` is not finished, and the game does not use it |
| `#\|` | the earlier English text of an entry whose text changed. The game does not read it |
| `#~` | an old entry. The game does not read it. The tool writes its places into a note `# aowmod place:` (section 11) |
| `msgctxt` | a free label for people and translation programs. The game never chooses by it (section 3) |
| `msgid` | the English text, letter by letter |
| `msgstr` | the translation. An empty one is not finished, and the game shows the next language instead |

- A long text goes on in more lines, each in quotes. `\n` is a line break, `\"` a quote, `\\` a backslash and `\t` a
  tab. The dictionaries of the original write `<eol>` for a line break, and the files write `\n`.
- The first entry has an empty `msgid` and holds the header. A file without a header works. The game reads three lines of
  it. `X-OpenAoW-Form` marks a file that is passed on (section 11). `Content-Type` is `text/plain; charset=UTF-8`, in any letter case and with or without quotes around the character
  set, and a file with another value is not used. `Language` names the language of the folder (section 7).
- `%s`, `%d` and `%0:s` stand for a name or a number that the game puts in. A translation has the same ones. A number
  before the colon names the position, so `%1:s` before `%0:s` turns the order around. A wrong placeholder does not
  stop the game. The player sees the sentence without its values. In a message that the port added (`OpenAoW`) the
  player sees the English sentence with its values.
- `Plural-Forms` in the header says how many forms a text with a number has, and which number takes which form. An entry
  with `msgid_plural` has one line for each form. A language with three of them writes:

```
"Plural-Forms: nplurals=3; plural=(n%10==1 && n%100!=11 ? 0 : n%10>=2 && n%10<=4 && (n%100<10 || n%100>=20) ? 1 : 2);\n"

#: ResStr
msgid "%s turn left"
msgid_plural "%s turns left"
msgstr[0] "ostao je %s krug"
msgstr[1] "ostala su %s kruga"
msgstr[2] "ostalo je %s krugova"
```

- A form that also serves other numbers than 1 needs the number in it, here `msgstr[0]` for 21. The game gives the number
  to every form, also where the English text for 1 has none. English has one text for every number in some places, such as
  `%s spell(s) dispelled`, and then `msgid` and `msgid_plural` are the same.
- A file without a usable line `Plural-Forms` takes the rule that the game knows for its language, or else one form for 1
  and one for all else. The log and `aowmod text check` say so. A number that the game does not know takes the last form.
- An entry with forms serves only a text with a number. Two entries without forms, one for each English text, serve it
  too, and so do the two rows of the dictionary of the original. The rule of the language that answers chooses: each number
  with the form of 1 takes the first text, such as 0 in French, and every other number takes the second. A text that says "1"
  in words and not with a value serves only 1. A number that the game does not know takes the second text. An entry with forms
  comes before the single ones, and both come before the dictionary. A form that is empty counts as missing.

## 3. Places

The same English word often needs two translations. The line `#:` says for which place an entry is.
The place is all that tells two entries with one English text apart. The label `msgctxt` does not. So a program that
merges entries has to keep the lines `#:`. Two different translations of one text for one place in one file are a mistake:
the last one counts, and the log has a line about them (section 6).

| place | texts |
|---|---|
| `AoW/form/control` | one control of a window, such as `AoW/TIWindow/Close` |
| `ResStr` | messages and the names that the code knows |
| `Release` | the texts of the rules: units, heroes, races, abilities, spells and the help |
| `Release/entry/member` | one text of one thing, such as `Release/units.Human.Swordsman/Name` |
| `Campaign` | the story and the texts of the campaign |
| `CampMaps` | the texts of the maps of the campaign |
| `CustMaps` | the texts of the other maps |
| `OpenAoW` | texts that the port added |

The entry of `Release` is a permanent name. It starts with `units.`, `heroes.`, `races.`, `abilities.`, `spells.`,
`text.`, `mapObjects.` or `battleObjects.`, and it does not change when a mod adds or moves something. An entry for
`Release` alone serves all of them. An entry for one whole place, such as `Release/units.Human.Swordsman/Name`, is
written for that place. Another place gets it only when nothing better is there (section 4). An entry without a line `#:`
serves every place.

## 4. Which translation the game takes

For each text the game asks in this order and takes the first answer:

1. an entry for exactly this place
2. an entry for the first part of the place alone, such as `Release`, or an entry without a place
3. the dictionary of the original, for German, French, Italian and Spanish
4. an entry for another whole place with the same first part, such as another unit
5. an entry for any other place. An entry for `OpenAoW` alone is the exception, because the name of a language stands
   at the word "English" there
6. the next language: `pt-BR` asks `pt`, and every language asks English
7. the English text itself

So a language that is half finished shows English for the rest. A text that stands once in the files serves every place
where the game uses it. A language of the original takes a folder as well: `Text/de` corrects single texts of the
German game.

## 5. The name of the language

The picker shows each language by its own name. The name is the translation of the word "English" for the place
`OpenAoW`. This is the entry of Lojban:

```
#: OpenAoW
msgid "English"
msgstr "jbobau"
```

The entry needs its place `OpenAoW`. Without a place it translates the word "English" everywhere, on maps too.

A translation program can break the word "English" into parts on two lines, and the picker still finds the entry.

The file has the last word. A language whose files do not have the entry gets its name from a short list in the game,
such as "Nederlands" for `nl` and "Português (pt-BR)" for `pt-BR`. A language that is not on the list shows its tag. The
list is a part of the game because the game runs without the culture data of .NET on every system (`strings.md`).

The label of the row is an entry too, with the place `AoW/TGamePlayDlg/LanguageLbl` and the text "Language".

The picker lists English, then German, French, Italian and Spanish when the installed game has the dictionaries, then
the folders in the order of their names. A language of the settings whose folder is gone stays in the list, and the
game shows English for it.

The settings keep the tag in `Language Tag` and the number of the original in `Language` (`platform.md` section 8). The
tag is the stronger one. A settings file with the number alone keeps its meaning. A start with no settings file, or with
a file that was not adopted, uses one answer for the import screen, for the texts shown before the settings are read, and
for the game. That answer is the language of the device. A locale of POSIX becomes a tag in that one place, so
`pt_BR.UTF-8` is `pt-BR`, `zh_TW` is `zh-TW` and `de_DE@euro` is `de-DE`. A device language the port does not ship uses a
folder of that language in the installed game, and otherwise English. The stored name of the folder is the tag, and a
different capital is another folder. Before the game files are installed there is no `Text` folder, so the answer there
can differ only for a language that the port does not ship. OK in the language row saves the language the row shows when
no language is saved yet, also when the player did not change the row. Cancel saves nothing.

## 6. What the log says

`openaow.log` helps the translator. A translator who needs the list of the missing texts plays on a desktop computer,
because an iPhone and an iPad do not show the log, and on Android a computer has to reach it over USB:

| platform | place of `openaow.log` |
|---|---|
| Windows | `%LOCALAPPDATA%\OpenAoW` |
| Linux | `$XDG_DATA_HOME/openaow`, by default `.local/share/openaow` in the home directory |
| macOS | `Library/Application Support/OpenAoW` in the home directory |
| iPhone and iPad | `Library/Application Support/OpenAoW` of the app. The Files app does not show this folder |
| Android | `Android/data/io.github.int19h.openaow/files/user` on the shared storage |

On a desktop `--user-data` and `--single-directory` move the log together with the files of the player, and the
environment variable `OPENAOW_LOG_DIRECTORY` moves the log alone.

The log has these lines:

- one line names the files of the language and how many entries each one has
- one line for each text that the language does not have, with its place. The text comes up when the game first needs
  it, so the list grows with the windows that the player opens:
  `The language nl has no text for AoW/TPopupWindows/EndMenu: Exit to Desktop`
- one line lists the characters that the fonts do not have, at most 40 of them, and the number of the rest
- one line for each folder or file that the game is not allowed to read, and for each broken file, with its path and the
  reason. The line comes once, also when the player opens the settings again. The game goes on without the file, and a language without a readable file is not in the picker. A link to a folder or a file counts as one
  that the game does not read
- one line for two folders or files whose names differ only in the letter case, as Linux allows. It names the one that the
  game uses, the first in the order of the letters with capitals first, and the one that it ignores
- one line for each text with two different translations for one place in one file, with both lines of the file and the
  one that counts
- one line for each file that has texts with forms and no usable line `Plural-Forms`, with the rule that the game takes

## 7. A broken file

A file with an error is not used, and a file that ends in the middle of an entry has an error too. The game shows one
sentence when it starts, in the language of the game, and it goes on with the other files of the language:

`The language file Text\nl\2-messages.po has an error in line 17 and is not used. Texts without another translation appear in English.`

A file for passing on (section 11) without its header line `X-OpenAoW-Form: public` is a broken file too, because the game
takes its codes for English texts. A file counts as one of codes when nine of ten of its texts have that form. Poedit 3.6 and the programs of gettext keep the line, and a program that writes a header
of its own can lose it. The log names the line, and the translator adds it again.

The log has the whole path and the reason:

`The language file ...\Text\nl\2-messages.po has an error in line 17 and is not used. Expected msgid and a quoted string.`

When the settings name a language without a readable file, because its folder is gone or refused, the game shows
English and says so with the name of the language and its folder. The player picks another language in the settings.

A file whose header names another language than its folder is probably in the wrong folder. The game uses it, and it shows
a sentence with the file and both languages. `pt_BR` and `pt-BR` are the same, a file for `pt` fits the folder `pt-BR`,
and an empty `Language` is no mistake.

## 8. Characters

The fonts of the game have the characters of western European languages (Windows code page 1252). An accent that is
written as a separate character joins its letter first. The game shows a question mark for every other character, and
the log lists them (section 6). Some fonts have no picture for a few characters of the code page. The player sees a
gap there (`deviations.md` section 343).

## 9. Saves

A save keeps what the original keeps: the names of the heroes, the cities and the items, the texts of the map and the
lines of the event history, in the language of the game that wrote it. The names of units, abilities and spells follow the
language of the running game. So a save opens in every language.

## 10. The code

| part | place |
|---|---|
| one catalog for each language, with the order of section 4 | `src/Rtl/Host/Localize/TextCatalog.cs` |
| the rule for the forms of a text with a number, and the rules of the known languages | `src/Rtl/Host/Localize/PluralRule.cs` |
| the running language and its tag | `src/Rtl/Host/Localize/LocalizationRuntime.cs` |
| the reader of PO files | `src/Formats/Texts/PoFile.cs` |
| the folders and the sentences for a broken file | `src/Game/Text/LanguageFiles.cs` |
| the list of the picker | `src/Game/Text/LanguageList.cs` |
| the names of languages that do not name themselves | `src/Game/Text/LanguageNames.cs` |
| the one lookup of a text of the port, with the values of a message | `src/Rtl/Host/Localize/PortMessage.cs` |
| the permanent name of a rules text | `ICatalogText` in `src/Engine/Storage` |
| the texts of the port in the five languages | `src/Game/Text` |
| the sentences of the hosts at the start and the stop | `src/Platform/HostText.cs` |
| the sentences for a file that was not read or written | `src/Game/Text/FileErrorText.cs` |
| the screen that asks for the game files, on a phone and on a desktop | `src/Platform/Import/ImportText.cs` |
| the code of an English text | `src/Rtl/Host/Localize/TextCode.cs` |
| the writer of PO files | `src/Formats/Texts/PoDocument.cs` |
| the tool `aowmod` | `src/ModTool` |

A text of the original with a number is a `PluralText` in a static field, and the game asks with
`GameEngine.TranslatePlural`. A text of the port with a number is one in `PortText`, and `PortMessage.FormatPlural` shows it.
A sentence is one text. A name or a number goes into it as a value, and the code does not join translated words.

The files of the port repair some texts of the original, each in the language that needs it. Such an entry has the place
`ResStr` alone.

Tests: `LanguageFolderTests` needs no installed game and reads the invented language in `testdata/language/zz`.
`LanguageRunTests` makes a language from the dictionaries of the installed game, with each text in brackets, and checks
every control of every form, every message, the rules and the first day of a map. It also checks the picker and its
layout at every size of the image.

`LanguageToolTests` and `LanguageCheckTests` check the tool with invented texts. `LanguageCheckTests` also finds the 20 wrong
values in the dictionaries of the installed game, runs the game in the test language, and fails when a language file of this
repository has an English text that is not one of the port. `LanguageExportTests` exports the installed game and finds every
row of its dictionaries at its place, and no published line has an English text.

## 11. The tool for language files

`aowmod` writes the files, carries the translations into a new version, and makes the form that is passed on. It is a
program for a desktop computer and runs from the sources: `dotnet run --project src/ModTool -- text export ...`. It reads
its input folders and never changes them. A command that writes takes one new or empty folder. The files appear there
together at the end, so a stop in the middle leaves no half of a language. The folder that a console is in, or a link, keeps
its place, and the files move into it one by one. A stop then leaves the rest in a folder `<name>.unfinished-…` beside it, and
the next run names both. `aowmod --help` explains each command.

| command | work |
|---|---|
| `aowmod text export --game <folder> --out <folder> [--language <tag>] [--added-maps]` | writes a language folder with every text of the installed game and no translation |
| `aowmod text merge --old <folder> --new <folder> --out <folder>` | carries the translations of the old folder into a new export |
| `aowmod text check <folder> [--game <folder>] [--all]` | lists the mistakes in the files |
| `aowmod text publish --in <folder> --out <folder>` | writes the form that is passed on |
| `aowmod text open --in <folder> --game <folder> --out <folder>` | makes a working folder from a published one, with the texts of the own game |
| `aowmod text pseudo --game <folder> --out <folder> [--added-maps]` | writes the test language |

**Export.** The tool starts the game without a window and without sound, and it notes each text that the game looks up. It
reads the campaigns and the maps too, which takes about a minute, and the console shows each map. So the places are those
of the game. The official translations stand in the notes `#.`. A text that the original translates in different ways has
one entry for each way. The seven files have a fixed order, and a second export of the same game is the same byte for
byte.

- A text of the program has the place `ResStr`, which the game looks for, and a second one with its name in the code, such
  as `ResStr/GameText.HillText`. The name is a hint for the translator.
- A text that is in no dictionary is in `7-untranslated-so-far.po`. When it comes from a map, a note names the map.
- The texts of maps that did not come with the game are left out. They can be many times as long as all else. With
  `--added-maps` they are in `8-added-maps.po`. A map counts as added when its dictionary has less than three quarters of
  its texts. A file of a campaign (`.cam`, `.csm`) never counts as added, whatever its share is.
- 252 texts have the note "The tool found no place where the game shows this text. Translate it last." They stand in a
  dictionary, and no form, no message of the program, no rule and no map asked for them while the export ran. Most are
  names of countries, texts of Windows dialogs and texts of the editor. They stay in the files, because the tool does not
  see a text that the game puts together later.
- A text with a number is one entry with `msgid_plural`. A note shows both official translations with a slash between them. With
  the tag of a language that the game knows, the header has its `Plural-Forms`, and the entry has a line for each form.
- A damaged map gives a message, and the export goes on.
- Two damaged rows of the original dictionary have zero characters, and the export leaves them out.
- Texts that the game shows without a lookup, such as the lines of the credits, are not in the export. A translation has no
  effect there.

**Merge.** The order of the entries, the places and the notes `#.` come from the export. The translations, the notes `#`,
the labels and the header come from the old folder.

- A text takes the entry that the game takes for its place (section 4).
- A text with a number takes the two translations of an older folder without forms as its first form and its others. It is
  marked `fuzzy` when one of them is missing, or when the language has more than two forms and the two are different.
- A translation that the old folder has for another place only is marked `fuzzy`.
- A changed English text is found by its place, or by its likeness when only a small part of it changed. At one place both
  texts share half of their pairs of neighbouring letters, and without a place three quarters. A changed text keeps the old
  translation with the mark `fuzzy`, and `#|` has the earlier text. The translator checks the entry and removes the mark.
  The game shows English until then. A text with less likeness is a new one. It stays empty, and the earlier one becomes an
  old entry.
- A translation whose text is gone stays as an old entry `#~` at the end of the file. When the text comes back, so does
  the translation. The entry has the form in which gettext writes it, so it keeps the notes, the marks and the
  translation. gettext drops the lines `#:` and `#.` of an old entry. So the places stand in a note `# aowmod place:`.
- A file that the export does not have gives its header, its notes and its old entries to the file that has most of its
  entries now. A header line that finds its place taken becomes a note at the end of that file, with the name of the old
  file.
- An entry without a translation stays too when a person wrote a note, a label, a flag or `#|` into it. The labels
  `meaning 2` and so on and the flags `fuzzy` and `…-format` come from the tool and do not count.
- When the old folder has `8-added-maps.po`, the export needs it too. The tool stops otherwise.
- A merge of the result with the same export changes nothing.

**The two forms.** A working folder has the English texts of the original game, so it stays with the translator. The
published folder has a code in place of each English text, and the game reads both. The code is `#` and the first 16
hexadecimal digits of the SHA-256 hash of the text in UTF-8 and Unicode form C, with a line feed for each line break. The
header has the line `X-OpenAoW-Form: public`. An entry with an English text in such a file works too. The notes `#.` are
left out, because they have the official translations.
The places, the translations, the marks `fuzzy`, the labels and the notes `#` stay. The tool warns about an English text of
the game in the name of a file, in the header, in a note, in a label and in a translation, and it names the place. A short
text counts when nothing else stands there, except in a translation, because many names stay the same. The last line of the
output says what the tool does not find.

`open` makes the working folder again, byte for byte when both games are the same. The English text of an old entry does not
come back, because the own game does not have it. It stays a code, and the entry still finds its text when the text comes
back. The same holds for the earlier text in `#|`.

**Check.** The command reads the files as the game does and lists each mistake with its file and its line. It ends with 0
when it finds none, with 1 when it finds one, and with 2 when it cannot run. Lines that start with "Look at this" are for a
person to decide and do not change that. A long list stops after 50 lines without `--all`.

| without the game | with `--game` also |
|---|---|
| files with an error, and codes without the line for them in the header | translations of texts that the game does not have |
| two translations of one text for one place | places that the game does not have |
| values such as `%s` that differ from the English text in number, position or letter | texts that are too long for their control |
| a shortcut letter `&` that the translation of a control lost | characters that the font of a control does not have |
| translations that are a code, which a translation program copied | the texts without a translation, which are no mistake |
| characters outside the fonts of the game | |
| files whose headers name different languages | |
| a line of a form with another number of line breaks | |
| look at this: a value that stands in the translation less often | |
| look at this: another number of paragraphs in a text outside the forms | |
| English texts in a file for passing on | |
| a missing or broken line `Plural-Forms`, and an entry with an empty form or another number of forms | |
| look at this: a form that serves other numbers than 1 and does not have the number | |

An entry that is empty, old or marked `fuzzy` is counted for each file and not checked. Each form `msgstr[0]`, `msgstr[1]` and
so on is checked like a translation, and it can have the values of `msgid` or those of `msgid_plural`. A published folder needs `--game` for
the values and the shortcut letters, because it has no English text.

For the last column the game starts twice without a window, in English and in the language, with an image of 640 by 480. The
check compares the buttons, labels, menus, tabs, lists and memos of every form at their first size. What is the same in English, a
text that is too long or a character that the font lacks, is not in the list. A text that the game fills in later, such as a
message or a hint, is not measured.

**Test language.** `pseudo` writes the language `x-test`. Each translation is the English text in brackets with one third
more letters, such as `[Close xx]`. Each form for several numbers is filled in the same way. A text on the screen without brackets is one that no lookup reaches, and a cut one shows
where a longer language has too little room.

## 12. What no language translates

Every other text that the player sees passes a lookup. `DrawnTextTests` and `PlainTextSourceTests` hold this list, and a new
text without a lookup fails them. Put such a text into `PortText`, show it with `PortMessage`, and add an entry to the four
files in `src/Game/Text`. When it belongs to this list, add its kind and the reason to the test.

`PlainTextSourceTests` does not see a text that goes through a variable or a constant to an error box or to a screen of a phone.
`DrawnTextTests` does not see a window, or a state of a window, that its run does not open.

| text | reason |
|---|---|
| names of players, and what they write in the chat | a person typed them |
| names of maps, heroes, cities and items, and the lines of the event history | a save and a map keep them in the language that wrote them (section 9) |
| names of files, folders, drives and songs | they name something on the disk |
| the time of a file (one form for every language), the size of an image, Roman numerals | they are not words |
| names of persons and companies in the credits, the legal notices | they are names, and a notice has legal force as it is |
| "Exception occurred during ..." and other reports of a fault of the program | they name an event of the code, and a report to the authors has to match it |
| the answers to the debug keys | they are for the work on the game |
| the log, the command line and its errors | they are for the authors and for scripts |
| the reason that the system or the program gives behind a sentence for a file | the system chooses its language. A phone has a translated sentence for the kind of a system error (deviations.md section 373) |
| texts in pictures | they are pixels |
| the window for a model at play (`src/Game/Seats`) | it has its own texts |
| the button "OK" on Android | the word is the same in every language |
| the original texts that pass a lookup and that the dictionaries of the game do not have | the port does not ship an English text of the original. A language folder can translate them |
