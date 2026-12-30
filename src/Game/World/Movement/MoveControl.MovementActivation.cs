using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.World.Movement;

public partial class MoveControl
{
    public void SetMapL(MapLevel level)
    {
        if (level == MapLevel)
        {
            return;
        }

        MapLevel = level;
        for (int parity = 0; parity < _fieldOffsets.Length; parity++)
        {
            for (int direction = 0; direction < _fieldOffsets[parity].Length; direction++)
            {
                _fieldOffsets[parity][direction] = MapLevel.HexNumberOffsets[parity][direction];
            }
        }
    }

    // The original leaves the path finder activated when a search throws, and every later search fails on the first
    // assertion. Every search of the port deactivates it in that case too (docs/specs/deviations.md section 154).
    // The assertion stands outside the try of this method and outside the try of each caller, so a search inside
    // another one does not end the outer one.
    public bool Activate(MoveControlSettings settings)
    {
        DelphiAssert.Assert(!_status.Contains(Statuses.Activated), message: "Assertion failure", file: @"D:\AoWDev\AoWE\inc\MoveT.PAS", line: 0x7ea8);
        DelphiAssert.Assert(settings.Source.X != MapCoordinate.None.X && settings.Source.Y != MapCoordinate.None.Y && settings.Source.MapLevel != MapCoordinate.None.MapLevel, message: "Assertion failure", file: @"D:\AoWDev\AoWE\inc\MoveT.PAS", line: 0x7ea9);
        if (settings.Status == MoveControlSettingsStatus.Failed)
        {
            return false;
        }

        _status |= Statuses.Activated;
        Settings = settings;
        try
        {
            TakeSettings();
        }
        catch
        {
            Deactivate();
            throw;
        }

        return true;
    }

    private void TakeSettings()
    {
        if (Settings.Status == MoveControlSettingsStatus.Idle)
        {
            MapContainer? container = Map.MapContainer;
            Settings.SetupMovePointData(container.Width, container.Height, container.LevelCount);
            MovePointsLimit = Settings.MovePointsMax;
        }
        else if (Settings.Status is MoveControlSettingsStatus.Processing or MoveControlSettingsStatus.Processed)
        {
            MovePointsLimit = Settings.MovePointsLimit;
        }

        Settings.EvenOffsets.CopyTo(_pointOffsets[0]);
        Settings.OddOffsets.CopyTo(_pointOffsets[1]);
        Player = Settings.Player;
        Source = new MapCoordinate(Settings.Source.X, Settings.Source.Y, Settings.Source.MapLevel);
        Destination = new MapCoordinate(Settings.Destination.X, Settings.Destination.Y, Settings.Destination.MapLevel);
        MovePointTable = Settings.MovePointTable;
        Mode = Settings.Mode;
        // Tactical movement retains its sprite in TCombatMoveControl.FUnitHS.
        // The base army cache is read only by world movement callbacks.
        // A tactical sprite on a world control is absent.
        ArmyHexSprite = this is CombatMoveControl ? null : Settings.ArmyHexSprite is ArmyHexSprite armyHexSprite ? armyHexSprite : null;
        SelectedUnits = Settings.SelectedUnits;
        TransporterArmy = Settings.TransporterArmy;
        _processedMapFields = Settings.ProcessedMapFields;
        SetMapL(Map.MapContainer[Source.MapLevel]);
        if (Mode.Contains(MoveModes.ExploredTerrainOnly) && Player is not null)
        {
            _movePoint = ExploredOnlyMoveOnMovePointProc;
            _exploredMask = MapField.ExploredFlag(Player);
        }
        else
        {
            _movePoint = DefaultMoveOnMovePointProc;
        }
    }
}
