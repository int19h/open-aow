using System.Collections.Immutable;
using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Graphics;
using Aow.Rtl;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.UI.Dialogs;

/// <summary>
/// The selection of one value or one ability with a finger, in the level-up window and in step 2 of the leader setup
/// (issue 778). The arrows of the values are too small for a finger. So a tap selects a value like an entry of a
/// list, the arrows are gone, and the two buttons below the lists change the value. One thing is selected at a time,
/// and a button is grey when it can change nothing. With a mouse the windows work as in the original.
/// </summary>
internal sealed class PointSelection
{
    // Port texts, in English in every language until issue 536 settles them.
    private const string DecreaseText = "Decrease";
    private const string IncreaseText = "Increase";

    private readonly ImmutableArray<PointValue> _values;
    private readonly AbilityColumn _own;
    private readonly AbilityColumn _available;
    private PointValue? _selectedValue;
    private bool _isTouch;

    public PointSelection(ImmutableArray<PointValue> values, AbilityColumn own, AbilityColumn available)
    {
        (_values, _own, _available) = (values, own, available);
        foreach (PointValue value in values)
        {
            value.Row.MousePressed += (_, e) => Select(value, shift: e.Shift);
        }

        own.Selected += (_, _) => DeselectOthers(own);
        available.Selected += (_, _) => DeselectOthers(available);
    }

    /// <summary>Follows a change between finger and mouse, and what the two buttons can do. Runs at each update of the open window.</summary>
    public void Update()
    {
        if (_isTouch != General.IsTouch)
        {
            _isTouch = General.IsTouch;
            foreach (PointValue value in _values)
            {
                value.ShowArrows(!_isTouch);
            }

            if (!_isTouch)
            {
                ForgetValue();
                _own.ShowEnabled(true);
                _available.ShowEnabled(true);
            }
            else if (_own.HasSelection)
            {
                _available.Deselect();
            }
        }

        if (_isTouch)
        {
            _own.ShowEnabled(_selectedValue?.CanLower ?? _own.CanAct);
            _available.ShowEnabled(_selectedValue?.CanRaise ?? _available.CanAct);
        }
    }

    /// <summary>Leaves no value selected. The entries of the lists stay as they are.</summary>
    public void ForgetValue() => Show(null);

    /// <summary>Lowers the selected value. False when no value is selected, so the button is for the list.</summary>
    public bool Lower()
    {
        _selectedValue?.Lower();
        return _selectedValue is not null;
    }

    /// <summary>Raises the selected value. False when no value is selected, so the button is for the list.</summary>
    public bool Raise()
    {
        _selectedValue?.Raise();
        return _selectedValue is not null;
    }

    private void Select(PointValue value, ShiftStates shift)
    {
        if (shift.Contains(ShiftStates.Tap))
        {
            _own.Deselect();
            _available.Deselect();
            Show(value);
        }
    }

    private void DeselectOthers(AbilityColumn column)
    {
        if (General.IsTouch)
        {
            ForgetValue();
            (column == _own ? _available : _own).Deselect();
        }
    }

    private void Show(PointValue? value)
    {
        _selectedValue?.ShowSelected(isSelected: false, list: _own.Names);
        _selectedValue = value;
        _selectedValue?.ShowSelected(isSelected: true, list: _own.Names);
        _own.ShowText(value is null ? null : DecreaseText);
        _available.ShowText(value is null ? null : IncreaseText);
    }
}

/// <summary>A list of abilities with their costs and the button that acts on the selected one.</summary>
/// <param name="names">The list of the names. Its objects are the ability ids.</param>
/// <param name="costs">The list of the costs beside it.</param>
/// <param name="button">The button below the list.</param>
/// <param name="canAct">Tells whether the button can do something with this ability.</param>
internal sealed class AbilityColumn(ListBox names, ListBox costs, Button button, Func<AbilityId, bool> canAct)
{
    // The gray of the other disabled texts is the color of the light buttons, so a black text gets a darker one.
    private static readonly Color s_disabledOnLight = new(96, 96, 80);

    private readonly Color _color = button.TextColor;
    private readonly Color _disabledColor = button.TextColor == Color.Black ? s_disabledOnLight : Color.Gray;
    private string? _replacedText;

    public ListBox Names => names;

    public bool HasSelection => names.Selected >= 0;

    public bool CanAct => HasSelection && canAct(AbilityId.FromInt32(ObjectToInt(names.Items.Objects[names.Selected])));

    /// <summary>Raised when a press selects another entry of one of the two lists.</summary>
    public event EventHandler? Selected
    {
        add
        {
            names.Changed += value;
            costs.Changed += value;
        }
        remove
        {
            names.Changed -= value;
            costs.Changed -= value;
        }
    }

    public void Deselect() => names.Selected = costs.Selected = -1;

    public void ShowEnabled(bool isEnabled)
    {
        button.CaptureInput = isEnabled;
        button.TextColor = isEnabled ? _color : _disabledColor;
    }

    /// <summary>Replaces the text of the button, and with null gives it its own one back.</summary>
    public void ShowText(string? text)
    {
        if (_replacedText is null && text is not null)
        {
            _replacedText = button.Text;
            button.Text = text;
        }
        else if (_replacedText is not null && text is null)
        {
            button.Text = _replacedText;
            _replacedText = null;
        }
    }
}
