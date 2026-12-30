namespace Aow.Game.Combat;

public enum RangedPathKind
{
    Arc50,
    Straight25,
    Arc100,
    Arc20,
    Arc35,
    TargetOnly,
    Straight25ClearObstacles,
}

public enum RangedTargetMarker
{
    Path,
    Ring7,
    Ring19,
}

public enum CombatTargetEvaluation
{
    None,
    Fireball,
    ShockWave,
    SacrificialFlame,
    DirectPath,
    BestAreaWithWalls,
    BestArea,
    BestEnemyArea,
    Tremors,
    AllSides,
    AllUnits,
    AllEnemies,
    Breath,
    WallPath,
    SelfDestructArea,
    RoundAttackArea,
}

public enum RangedEventKind
{
    Default,
    Fireball,
    ChainLightning,
    Tremors,
    Resurrection,
    DiseaseCloud,
    ShockWave,
    SacrificialFlame,
    Terror,
    FrostBeam,
    SacredWrath,
}

public enum RangedImpactKind
{
    None,
    Breath,
    HurlBoulder,
    FireCannon,
    CallFlames,
    GreatHail,
    Ooze,
}

public enum RangedTargetMode
{
    Keep,
    Clear,
    Caster,
    Swarm,
    SolarFlare,
}

public enum ScreenTargetKind
{
    Units,
    Terrain,
}

public enum BattleParticleStyle
{
    Default,
    Death,
    Decay,
}

public enum TouchMoveKind
{
    Default,
    SelfDestruct,
    RoundAttack,
    WallCrushing,
    Possession,
}
