using System.Collections.Immutable;
using Aow.Game.Magic.Abilities;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Windows;
using Aow.Graphics;

namespace Aow.Game.UI.Dialogs;

/// <summary>One value of a hero that skill points are spent on, with its row in the window (issue 778).</summary>
internal sealed class PointValue
{
    private readonly Button _up;
    private readonly Button _down;
    private readonly Func<Hero> _hero;
    private readonly Func<Hero?> _lowestHero;
    private readonly Func<Hero, int> _read;
    private readonly Action<Hero, int> _write;
    private readonly int _texture;
    private readonly ImmutableArray<(Label Label, Color Color)> _labels;

    private PointValue(Panel row, Button up, Button down, Func<Hero> hero, Func<Hero?> lowestHero, Func<Hero, int> read, Action<Hero, int> write)
    {
        Row = row;
        (_up, _down) = (up, down);
        (_hero, _lowestHero) = (hero, lowestHero);
        (_read, _write) = (read, write);
        _texture = row.ImageLibraryIndexTexture;
        _labels = [.. row.Children.OfType<Label>().Select(label => (label, label.TextColor))];
    }

    /// <summary>
    /// The six values of a window. A hero keeps to its limits and to the points that are left when it gets another number.
    /// </summary>
    /// <param name="find">A control of the window by its name in the layout.</param>
    /// <param name="hero">The hero that the window edits.</param>
    /// <param name="lowestHero">The lower arrow stops at the values of this hero, and without one at no points.</param>
    public static ImmutableArray<PointValue> All(Func<string, UIComponent> find, Func<Hero> hero, Func<Hero?> lowestHero)
    {
        return
        [
            Value("Att", read: static hero => hero.UnitAttack, write: static (hero, value) => hero.SetUnitAttack(value)),
            Value("Def", read: static hero => hero.UnitDefense, write: static (hero, value) => hero.SetUnitDefense(value)),
            Value("Dam", read: static hero => hero.UnitDamage, write: static (hero, value) => hero.SetUnitDamage(value)),
            Value("Res", read: static hero => hero.UnitResistance, write: static (hero, value) => hero.SetUnitResistance(value)),
            Value("Hit", read: static hero => hero.UnitHits, write: static (hero, value) => hero.SetUnitHits(value)),
            Value("Mov", read: static hero => hero.UnitMoves, write: static (hero, value) => hero.SetUnitMoves(value)),
        ];

        // The names of the controls in both layouts: AttPnl is the row, AttUp and AttDn are its arrows.
        PointValue Value(string name, Func<Hero, int> read, Action<Hero, int> write)
            => new(
                (Panel)find($"{name}Pnl"),
                up: (Button)find($"{name}Up"),
                down: (Button)find($"{name}Dn"),
                hero: hero,
                lowestHero: lowestHero,
                read: read,
                write: write);
    }

    public Panel Row { get; }

    // The hero alone knows its limits, so the question asks for one more and takes it back.
    public bool CanRaise
    {
        get
        {
            Hero hero = _hero();
            int value = _read(hero);
            _write(hero, value + 1);
            bool isRaised = _read(hero) > value;
            _write(hero, value);
            return isRaised;
        }
    }

    public bool CanLower => _read(_hero()) > (_lowestHero() is { } lowestHero ? _read(lowestHero) : 0);

    public void Raise() => _up.RaiseClick();

    public void Lower() => _down.RaiseClick();

    public void ShowArrows(bool isVisible) => _up.Visible = _down.Visible = isVisible;

    /// <summary>Gives the row the colors of a selected entry of the list, or its own ones.</summary>
    public void ShowSelected(bool isSelected, ListBox list)
    {
        Row.ImageLibraryIndexTexture = isSelected ? list.ImageLibraryIndexTSelected : _texture;
        foreach ((Label label, Color color) in _labels)
        {
            label.TextColor = isSelected ? list.TextSelectedColor : color;
        }
    }
}
