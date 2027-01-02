using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>Issue 824. A list at its end stays at its end when the image gets another size, and every other one keeps its first row.</summary>
public sealed class SizeChangeLists824Tests : SizeChangeTestBase
{
    private const int EventCount = 40;

    [InstalledFact]
    public void TheEventsStayAtTheirEndOrAtTheirFirstRow() => BootWorld(1_366, 1_024, body: static (form, displayHost) =>
    {
        ListBox events = form.UI.PlayerInfoWindow.EventList;
        events.Items.Clear();
        for (int i = 0; i < EventCount; i++)
        {
            _ = events.Items.Add($"event {i}");
        }

        TitleSceneSizeTests.Step(form);
        foreach (((int, int) start, (int, int) end) in SizePairs)
        {
            foreach (int? first in (int?[])[null, 0, 7])
            {
                Turn(form, displayHost, size: start);
                Scroll(form, list: events, row: first ?? EventCount);
                int shown = events.FirstShownItem;
                Assert.Equal(first ?? (EventCount - events.VisibleRows), shown);
                Turn(form, displayHost, size: end);
                Assert.Equal(first ?? (EventCount - events.VisibleRows), events.FirstShownItem);
                AssertBar(events);
                Turn(form, displayHost, size: start);
                Assert.Equal(shown, events.FirstShownItem);
                AssertBar(events);
            }
        }
    });

    // All events fit, and then they do not. The newest one is the last.
    [InstalledFact]
    public void TheNewestEventStaysInThePictureWhenNotAllFitAnyMore() => BootWorld(1_366, 1_024, body: static (form, displayHost) =>
    {
        ListBox events = form.UI.PlayerInfoWindow.EventList;
        foreach ((int, int) size in ((int, int)[])[(800, 600), (1_133, 744)])
        {
            FillEvents(form, count: EventCount);
            int count = events.VisibleRows - 1;
            FillEvents(form, count: count);
            Assert.Equal(0, events.FirstShownItem);
            Turn(form, displayHost, size: size);
            Assert.InRange(events.VisibleRows, low: 1, high: count - 1);
            Assert.Equal(count, events.FirstShownItem + events.VisibleRows);
            AssertBar(events);
            Turn(form, displayHost, size: (1_366, 1_024));
            Assert.Equal(0, events.FirstShownItem);
        }
    });

    // The chat wraps again at each width. Its end stays its end, and a text in the middle keeps its first character.
    [InstalledFact]
    public void TheChatStaysAtItsEndOrAtItsFirstCharacter() => BootWorld(1_366, 1_024, body: static (form, displayHost) =>
    {
        ChatWindow chat = form.UI.ChatWindow;
        chat.MainWindow.Visible = true;
        for (int i = 0; i < EventCount; i++)
        {
            _ = chat.ChatMemo.Items.Add($"{i}: " + string.Join(' ', values: Enumerable.Repeat($"word{i}", count: 30)));
        }

        TitleSceneSizeTests.Step(form);
        foreach (((int, int) start, (int, int) end) in SizePairs)
        {
            Turn(form, displayHost, size: start);
            chat.ChatScrollBar.Position = chat.ChatMemo.Lines.Count;
            TitleSceneSizeTests.Step(form);
            Assert.True(IsAtEnd(chat.ChatMemo));
            Turn(form, displayHost, size: end);
            Assert.True(IsAtEnd(chat.ChatMemo), userMessage: $"{start} to {end}");

            Turn(form, displayHost, size: start);
            chat.ChatScrollBar.Position = chat.ChatMemo.Lines.Count / 2;
            TitleSceneSizeTests.Step(form);
            int top = chat.ChatMemo.ListOffset;
            int character = CharactersBefore(chat.ChatMemo, line: top);
            Turn(form, displayHost, size: end);
            int newTop = chat.ChatMemo.ListOffset;
            Assert.InRange(character, low: CharactersBefore(chat.ChatMemo, line: newTop), high: CharactersBefore(chat.ChatMemo, line: newTop + 1) - 1);
            Assert.Equal(newTop, chat.ChatScrollBar.Position);
            Turn(form, displayHost, size: start);
            Assert.Equal(top, chat.ChatMemo.ListOffset);
        }
    });

    private static bool IsAtEnd(Memo memo) => memo.ListOffset > 0 && memo.ListOffset + memo.CountVisibleRows() == memo.Lines.Count;

    private static int CharactersBefore(Memo memo, int line) => memo.Lines.Take(line).Sum(static text => text.Length);

    // The cursor of a message stays behind the character that the player typed last.
    [InstalledFact]
    public void TheCursorOfATextStaysAtItsCharacter() => BootWorld(1_366, 1_024, body: static (form, displayHost) =>
    {
        UIContext ui = form.UI;
        ui.ChatWindow.MainWindow.Visible = true;
        Memo memo = ui.ChatWindow.ChatMemo;
        memo.Editable = true;
        memo.Redraw = true;
        memo.Items.Clear();
        _ = memo.Items.Add("");
        TitleSceneSizeTests.Step(form);
        string text = string.Join(' ', values: Enumerable.Repeat("many words", count: 60));
        foreach (char character in text)
        {
            _ = memo.CheckKeyPress(Cp1252.Byte(character));
        }

        Assert.Equal(text, memo.Items[0]);
        HashSet<int> lines = [];
        foreach (((int, int) start, (int, int) end) in SizePairs)
        {
            Turn(form, displayHost, size: start);
            AssertCursor();
            Turn(form, displayHost, size: end);
            AssertCursor();
        }

        // The sizes wrap the text in different ways.
        Assert.True(lines.Count > 2);

        void AssertCursor()
        {
            int line = Read("_currentLine");
            _ = lines.Add(line);
            Assert.Equal(Read("_realColumn"), CharactersBefore(memo, line: line) + Read("_currentColumn"));
            Assert.InRange(line, low: 0, high: memo.Lines.Count - 1);
        }

        int Read(string name) => (int)MemberNames.Field(typeof(Memo), name: name)!.GetValue(memo)!;
    });

    // Another height for another reason is no business of this rule: the player pulls the edge of the panel.
    [InstalledFact]
    public void AListThatGetsAnotherHeightWithTheSameImageBehavesAsBefore() => BootWorld(1_366, 1_024, body: static form =>
    {
        ListBox events = form.UI.PlayerInfoWindow.EventList;
        events.Items.Clear();
        for (int i = 0; i < EventCount; i++)
        {
            _ = events.Items.Add($"event {i}");
        }

        TitleSceneSizeTests.Step(form);
        Scroll(form, list: events, row: EventCount);
        int first = events.FirstShownItem;
        form.UI.PlayerInfoWindow.MainWindow.WinHeight -= 60;
        form.UI.PlayerInfoWindow.MainWindow.Aligned = false;
        TitleSceneSizeTests.Step(form);
        Assert.Equal(first, events.FirstShownItem);
    });

    private static void FillEvents(MainForm form, int count)
    {
        ListBox events = form.UI.PlayerInfoWindow.EventList;
        events.Items.Clear();
        for (int i = 0; i < count; i++)
        {
            _ = events.Items.Add($"event {i}");
        }

        TitleSceneSizeTests.Step(form);
        Scroll(form, list: events, row: 0);
    }

    private static void Scroll(MainForm form, ListBox list, int row)
    {
        list.VerticalScrollBar!.Position = row;
        TitleSceneSizeTests.Step(form);
    }

    private static void AssertBar(ListBox list) => Assert.Equal(list.FirstShownItem, list.VerticalScrollBar!.Position);
}
