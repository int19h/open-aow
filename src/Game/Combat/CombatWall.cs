// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Rtl;
namespace Aow.Game.Combat;

// WallType. HitPoints. Locked
public class CombatWall : CombatObject
{
    private const DamageTypes AllDamageTypes = DamageTypes.Fire | DamageTypes.Cold | DamageTypes.Lightning | DamageTypes.Magic | DamageTypes.Poison | DamageTypes.Death | DamageTypes.Holy | DamageTypes.Physical | DamageTypes.Wall | DamageTypes.NonSpecific;

    // Combat.pas:1670
    public new const int ClassId = 131_759;

    // Combat.pas:1660
    public CombatWall(CustomNode? owner) : base(owner)
    {
        Position = PositionOffParty;
        ControlMode = CombatObjectControlModes.None;
    }

    private int _wallType;
    private int _hitPoints;
    private readonly bool _locked;

    // Combat.pas:1724
    public override void PersistFields(IPersister persister)
    {
        base.PersistFields(persister);
        _wallType = persister.RawByte("WallType", value: _wallType.TruncateToByte());
        _hitPoints = persister.Byte("HitPoints", value: _hitPoints.TruncateToByte());
    }

    // Combat.pas:1673
    public override int GetTargetPriority()
    {
        if (TargetPriorityInvalid)
        {
            int count = TargetedBy.Count(static attacker => attacker.CombatValue == 0);
            TargetPriority = 0;
            TargetPriority = Combat.Sides[(int)CombatSideIndex.Defender].Sum(static combatObject => combatObject.IncomingCombatValue - combatObject.IncomingWallCombatValue);
            TargetPriority = (count + 2) * TargetPriority;
            TargetPriorityInvalid = false;
        }

        return TargetPriority;
    }

    // Combat.pas:1693
    public override int GetTargetStrength() => !_locked ? !Combat.CombatData.WallBreached ? 10 : 1 : 0;

    // Combat.pas:1752
    public override bool IsLocked() => _locked;

    // Combat.pas:1731
    public override int GetDefense() => 0;

    // Combat.pas:1734
    public override int GetResistance() => 3;

    // Combat.pas:1746
    public override DamageTypes ImmunityTypes
    {
        get
        {
            DamageTypes result = DamageTypes.Wall;
            return AllDamageTypes & ~result;
        }
    }

    // Combat.pas:1740
    public override int Hits => _wallType == (int)WallType.Stone ? 10 : 5;

    // Combat.pas:1743
    public override int HitPoints => _hitPoints.TruncateToSByte();

    // Combat.pas:1755
    public override void SetHitPoints(int hitPoints) => _hitPoints = hitPoints;

    // Combat.pas:1712
    public override void Activate(Battle combat)
    {
        base.Activate(combat);
        combat.CombatData.Wall = this;
    }

    // Combat.pas:1718
    public override void Deactivate()
    {
        Combat.CombatData.Wall = null;
        base.Deactivate();
    }

    // Combat.pas:1701
    public override int FastBattleRoundDistance() => 0;

    // Combat.pas:1764
    public override void Show(int frame, int direction, int x, int y, in LockedSurface surface)
    {
        switch (_wallType)
        {
            case (int)WallType.Wood:
                ImageDraw.Required(Engine.GamePack.CombatImages, index: 21).Show(x + 15, y + 5, lockedSurface: surface);
                break;
            case (int)WallType.Stone:
                ImageDraw.Required(Engine.GamePack.CombatImages, index: 22).Show(x + 15, y + 5, lockedSurface: surface);
                break;
            default:
                break;
        }
        HitChance.ShowHitPercent(percent: HitChance.HitPointsToHitPercent(hits: Hits, hitPoints: _hitPoints.TruncateToSByte()), x: x, y: y - 10, surface: surface, engine: Engine);
    }

    // Combat.pas:1773
    public override void ShowAttackAnimation(int frame, int direction, int x, int y, in LockedSurface surface)
        => Show(frame, direction, x, y, surface);

    // Combat.pas:1776
    public override void ShowHitAnimation(int frame, int direction, int x, int y, in LockedSurface surface)
        => Show(frame, direction, x, y, surface);

    // Combat.pas:1758
    public override void DestroyObject()
    {
        base.DestroyObject();
        Combat.CombatData.WallBreached = true;
    }

    // Combat.pas:1737
    public override string IdString() => "Wall";

    // Combat.pas:1704
    public void Setup(byte id, int wallType, CombatPlayerId combatPlayerIndex)
    {
        Id = id;
        _wallType = wallType;
        _hitPoints = Hits.TruncateToByte();
        SetCombatPlayer(combatPlayerIndex);
    }
}
