# Deliberate deviations from the original

The port fixes bugs of the original where the user decides so. Bug-for-bug compatibility is not a
goal in itself (decision of 2026-11-26, issue 396). This file lists each deliberate deviation:
the issue, what differs, and how each test layer that compares the port with the original
handles it. A deviation is one of three kinds of handling in a layer:

- **unaffected**: the layer's inputs never reach the difference, or both sides agree on them.
- **emulated**: the layer's hosts run with the test-only switch `AOW_EMULATE_ORIGINAL_BUGS=1`.
  The hosts read it at entry (`GateSwitches.EmulateOriginalBugs`), and the engine's loads take
  it as the default of their load context (`IEnginePersistableFactory.EmulateOriginalBugs`).
  Only the drivers that compare the port with the original set it, each in the one place that
  starts its host process. The game's own loads, the playtest builds and the crash checks run
  without it. Emulation serves a difference that later game state depends on, where a comparer
  rule on one save cannot hold the following days equal.
- **comparer rule**: the comparison ignores or maps the difference. It serves a difference that
  stays inside the compared output and changes no later state.
- **recaptured**: the reference of a fixture is a new capture of the original in a setup where
  both rules give the same result.

## 1. Bit lists read past their stored bits (issue 396)

**Original.** `TBitList.LoadFromStream` raises a stored count to its capacity, a multiple of 32,
and then reads the bit bytes of the raised count (`Engine.pas` 4743 to 4789). A list whose count
does not fill 32 bits, as a first `Put` on an empty list leaves it, takes up to 3 bytes of the data
that follows it in the stream as bits. That is the data of the next member of the owner, or data
outside the owner. The three stored bit lists are `Sign.TextSeen`, `PlayerStructure.VictoryLocations`
and `Player.AIValidAttackPlayers`. A spurious attack bit changes later AI decisions. A spurious
seen bit changes the sign animation of the seated player.

**Port.** The live value is a `List<bool>`. A load takes the stored bits and keeps the stored count.
`PersistSupport.BitList` packs the list on save and reads it on load. With the switch off, the count
stays the stored count. The bytes after the stored bits stay the next member's data. They are not
bits and they are not part of the count. A write past the end still grows the count in play. With
the switch on, the load raises the count to the capacity and takes the bytes the original takes:
from the image on an image load (`BitListNode.ReadPast`), and from the owner's following members for
`Player.AIValidAttackPlayers` on a document load (`PersistSupport.BitListOverRead`). The three lists
share this load. Each stores default byte 0 in the original files and in the converted saves, so the
list has no default field. A stored default other than 0 is read as false, and a save writes 0. The
own format stores the count and the bits a list holds (`own-formats.md`, `persistence-tree.md`).

**Census (2026-11-26).** Short lists are in 3 saves of the installed game (13 attack lists in
`Save/After the Fall.asg`, one sign in each of `Save/After the Fall 1.asg` and `2.asg`), in the
oracle starts `campaign_transfer.acg` (one sign), `pbem.asg` and `pbem_source.asg` (one attack
list each), and in 59 of the 171 own saves of the user's 2026-11-26 playtest snapshot (103 signs
in 54 files, 50 attack lists in 15 files). No `VictoryLocations` has a short count.

| layer | handling |
|---|---|
| product tests | `PersistEquivalenceTests` pins the stored count on the game's load for all three lists, and the raised count and the stolen bytes on the emulated load. `ListShapeTests` pins the document's stored count and the image bytes past a short list. The persistence equivalence and corpus tests compare two port paths that share `PersistSupport.BitList`, so they run without the switch and prove the game's load |
| persistence | unaffected: G1, G2, the own round trip and the converter check move the stored count and bits, never a load's raised list |
| oracle | emulated: the oracle runner starts each headless host with the switch, so the scenario runs and the own resumptions load as the original does. The play-by-email and campaign transfer starts hold short lists, and their later days depend on the attack bits. The campaign victory and campaign heroes starts store the sign at count 32, so those two load alike with or without the switch |
| scenarios, frames | emulated: the frame verification harness starts each game host with the switch, because the fixtures compare state with the original's |

## 2. The battle camera follows the seated player's units (issue 346)

**Original.** After the battle AI moves a unit, the camera centres on it when the unit's combat
slot equals the seated player's game player number (`AoWTC.pas` 2073 to 2132). The two numbers are
of different kinds, so the camera follows a unit only when they happen to be equal.

**Port.** The fix compares the combat slot with the seated player's combat slot. View only: no
game state or save changes.

| layer | handling |
|---|---|
| frames | recaptured: the `actions-tactical-auto` fixture is a new native capture of a battle where the seated side's combat slot equals its game player number, so both rules centre the camera on the same units (decision of 2026-11-25). The old fixture differed only in the order edge hexes were first drawn, which picks a decoration variant |
| oracle, scenarios | unaffected: the camera changes no save and no state the comparisons read |

## 3. The item library checks library ids for duplicates (issue 346)

**Original.** `TItemLibrary.AddChild` renumbers an added item when `FindItem(FLibraryID)` finds a
match (`Army.PAS` 4909 to 4913). `FindItem` searches world item ids, so two library items can share
one library id, and an item whose library id equals an unrelated world item id is renumbered for
no reason.

**Port.** `ItemLibrary.AddChild` searches the library's own ids (`FindLibraryId`) and renumbers
only a real duplicate (`ItemLibraryIdTests`).

| layer | handling |
|---|---|
| oracle, scenarios, frames, persistence | unaffected: no compared run adds an item to a library whose library id matches a world item id or another library item (the gate of issue 346 passed with no rule) |

## 4. Unit loads clamp stale hit points and move points (issue 404)

**Original.** `TUnit.ReadWrite` reads `FMovePoints` and `FHitPoints` straight into their fields
without clamping against the unit resource (`Unit.PAS` 2139 to 2140). Every runtime write clamps
both fields (`TUnit.SetMovePoints` at `Unit.PAS:1937` and `TUnit.SetHitPoints` at
`Unit.PAS:1945`). Shipped scenarios saved before patch 1.36 lowered unit stats in `Unitres.pfs`
keep their pre-patch hit points until the unit takes damage or heals, and keep their pre-patch
move points until the first turn refresh calls `SetMovePoints(Moves)`. Those extra hit points
enter `TUnit.GetDefensiveStrength`, which shifts day-1 AI evaluation on affected maps.

**Port.** On a normal load (`!persister.EmulatesOriginalBugs()`), `Unit.PersistFields` clamps
`_hitPoints` to `GetHits()` and `_movePoints` to `Moves` right after `UnitResource` loads. Under
`AOW_EMULATE_ORIGINAL_BUGS=1`, the load keeps the raw stored values so the oracle runs stay
aligned with `AoW.exe`. The `hit-points` and `move-points` invariant rules waive only their upper
bounds while `InvariantWorld.EmulateOriginalBugs` (defaulting to
`GateSwitches.EmulateOriginalBugs`) is true, and keep their lower bounds active everywhere.

**Census (2026-11-27).** Across the 23 shipped custom maps (`Scenario/Custom/*.hsm`), 89 units
across 11 maps store `FHitPoints > Hits` (`After the Fall.HSM` 7, `Blood Isles.hsm` 2,
`Cold Fusion.hsm` 2, `First Conflict.hsm` 4, `Heartwood Forest.HSM` 18, `Icedale.hsm` 38,
`Kin Slayers.hsm` 4, `Mine All Mine.hsm` 6, `Mountain Clash.hsm` 3, `Reign of Chaos.hsm` 3,
`Tutorial.hsm` 2). Three units across 2 maps store `FMovePoints > Moves` (`Cold Fusion.hsm` 2,
`Reign of Chaos.hsm` 1). Among the 14 oracle scenarios, `large` (`After the Fall.HSM`) carries 2
such units and `underground` (`Mine All Mine.hsm`) carries 6.

| layer | handling |
|---|---|
| product tests | `PersistEquivalenceTests` pins both sides of the switch (normal load clamps `HitPoints` and `MovePoints`, emulated load keeps the raw stored values). `InvariantRuleTests` pins the upper-bound waiver and active lower bounds of `HitPointsRule` and `MovePointsRule` |
| persistence | unaffected: G1, G2, the converter check and the own-format round trips move stored fields without running `Unit.PersistFields`, and `PersistCorpusTests` compares two port paths that share `Unit.PersistFields` |
| oracle | emulated: the oracle runner runs each headless host with `AOW_EMULATE_ORIGINAL_BUGS=1`, so `large` and `underground` load the raw values and match `AoW.exe` saves and day-1 AI evaluation, while the invariant checker waives only the upper bounds |
| scenarios, frames | emulated: the frame verification harness runs each game host with `AOW_EMULATE_ORIGINAL_BUGS=1` so state and frame comparisons match the original, and the invariant checker waives only the upper bounds |

## 5. Restored windows refresh cached game-object lists (issue 334)

**Original.** `TGeneral.ShowWindows` (`AoWWinMan.pas` 436 to 451) restores `MagicWin.Dlg.Visible`
and `AoWRealm.RealmWin.Dlg.Visible` directly without refreshing their list boxes. The change
handlers for both windows are visibility-gated: `GlobalMagicChanged` and `MagicPlayerChanged` in
`E3Globals.pas` (lines 194 to 197) skip refresh when `MagicWin.Dlg.Visible` is false, and the
handlers in `aowMapEvents.pas` skip `RealmWin.UpdateOverview` when `RealmWin.Dlg.Visible` is false.
A global enchantment disposed while the magic window is hidden stays as a dangling pointer in the
restored global list. On the seat-change path the original called `ShowWindows` and then rebuilt
the realm overview when visible (`aowMapEvents.pas` 433) and the player enchantment and power
source lists (`aowMapEvents.pas` 435), so the player lists and the realm overview were never stale
after a restore on that path. At battle end the original refreshed the player magic lists but
neither the realm overview nor the global list.

**Port.** `General.ShowWindows` restores the two windows through `MagicWindow.RestoreMagic` and
`RealmWindow.RestoreOverview`. `General.RestoreGameWindows` uses the same two helpers but has no
caller in the product today. `RestoreMagic` refreshes the player enchantment list, the power source
list and the global enchantment list before showing the window when a strategic map is active. The
extra rebuild of the player lists and the realm overview on the seat-change path (`MapEvents.cs:508`)
is harmless because those lists were already rebuilt there. The battle-end path
(`CombatMapEvents.cs:89`) is where the realm half of the fix matters. `RestoreOverview` shows the
window first and then refreshes the selected overview tab, and the other tabs rebuild on a tab
change. In hotseat play the global enchantment list is now rebuilt for the newly seated player.
Before the fix that player saw the previous player's list.

| layer | handling |
|---|---|
| product tests | `GlobalEnchantmentLifetimeTests` pins the refresh on `MagicWindow` (both restore paths) and `RealmWindow` when an object is disposed while hidden |
| oracle, persistence | unaffected: UI list refreshes change no game state and no save |
| scenarios, frames | unaffected: no compared fixture restores a window over a stale list, and live lists match when nothing changed while hidden |

## 6. CombatUnit translate pass visits its troop in place (issue 439)

**Original.** `TCombatUnit.ReadWrite` tests `Stream.StorageMode * [smRead, smCompare] = [smRead]`
(`AoWEPACK/inc/Combat.pas:1386`, binary mask `0x41` at `AoWEPACK.dpl 0x5572527C`).
`TTranslateStorageStream` sets `[smRead, smText, smTranslate]`, so it enters the load branch,
passes the uninitialized local `U: TAbstractUnit` (declared at `Combat.pas:1383`) to
`rwCreateEObject` (which visits whatever the stack holds), calls `SetUnit(U)`, and replaces `FUnit`.

**Port.** `CombatUnit.PersistFields` tests `if (persister.Loading)` (`src/Game/Combat/CombatUnit.cs:54`).
`TranslatePersister` reports `Loading` as `false`, so a translate visit takes the `else` branch
and visits `Troop` in place through `persister.Created` without replacing it. No translate pass in
the port reaches a `Battle` today (only `GamePack`, `Campaign`, and day-0 `StrategicMap` run
translation).

| layer | handling |
|---|---|
| product tests | `RecoveredConstantCorrectionsTests.CombatUnitPersistFieldsKeepsTroopDuringTranslateVisit` pins that a `TranslateVisit` over `CombatUnit` visits `Troop` in place and keeps it |
| oracle, scenarios, frames, persistence | unaffected: no translate pass in the port visits a `Battle` or `CombatUnit`, and no compared run takes the translate branch on `CombatUnit` |

## 7. A tactical attack on a walled city runs without a wall breaker (issue 415)

**Original.** `TTacticalCombat.Execute` refuses a battle at a walled city with `crCannotBreachWall`
unless an attacking object has wall breaching or wall passing (`TTacticalCombat.ValidateWallCombat`,
`AoWTC.pas` 5145 to 5155 and 5162 to 5167). The features come from abilities 1, 165, 36 and 66
(passing) and 117, 24, 65 and 44 (breaching) (`Unit.PAS` 179 to 187), and from a hero who can
cast a combat spell with wall damage (`Combat.pas` 1164 to 1175). Once a battle runs, the battle
AI sets a flee flag for an attacker that faces a standing wall (`AoWTC.pas` 1689 to 1690). The
flag clears only for a unit that passes or crushes the wall (abilities 1, 36, 66 and 117,
`AoWTC.pas` 1750 and 1859), that has an ability or a castable spell with wall damage
(`AoWTC.pas` 1868 and 1877), or that finds a damaging move against the wall (`AoWTC.pas` 1186,
1242, 1464 and 1515). While the flag is set, phase 4 gives every attacking unit with move points
a move to a flee location valued above every other move (`AoWTC.pas` 1993 to 2003).

**Port.** The owner's ruling of 2026-11-27: the attack is legal, because ranged attacks and spells
reach the defenders over the wall, and a battle's goal is not always full victory.
`TacticalBattle.Execute` no longer refuses the battle. The rules inside the battle are the
original's: a shot or a spell over a wall is allowed, and a standing wall hex on its path is an
obstacle with a chance to stop it (`MakeRangedPath`, `AoWTC.pas` 553, `TacticalTables.cs`).
The flee flag keeps the original's rules. While it stands, the battle AI takes the flee move from
one kind of unit only: a unit that plans a shot or a spell at a defending unit whose value stays
positive after `EvalPath` has weighed the walls and units on the path, from where the unit stands
in any round, or after a walk into range in rounds 1 to 3 (`BattleAI.NoteSiegeShooter`). A spell
needs a caster that can cast it now (`CanCastSpellInstantly` in the hero loop of `CheckUnit`). Every
other attacking unit gets the original's flee move: a melee unit, a ranged unit out of range after
round 3, and a unit whose damage evaluation found a defender it cannot reach. An army with nothing
that reaches a defender retreats as a whole, as in the original.

The rule applies to every attacker that faces a standing wall while the flag stands. One class of
army changes beyond the ruling's own case: an army that holds a breaching or passing feature which
fails the original's clear conditions in the turn at hand (`AoWTC.pas` 1750, 1859, 1868 and 1877
read the current player's own unlocked units, with an enabled ability or a castable spell). Examples
are a breaker that died, a locked Flying unit, a breaker in an allied army, and a hero whose wall
spell is not castable this turn. The original sent that whole army away. The port keeps its
shooters and sends the rest away.

**Termination.** Neither the original nor the port has a round limit (`CombatMap.Round` has no cap,
and a battle ends when a side has no undestroyed conquer object or a leader falls). The port adds a
guard: after the approach rounds 1 to 3, 3 consecutive attacker rounds without damage to a defending
unit end every stay (`BattleAI.CountSiegeRound`), and the whole army takes the original's flee
moves. A round counts as damage when any enabled defending combat unit in the battle data has fewer
hit points than at the start of the previous attacker round, or when a defending unit of that start
is gone from the battle. The count reads the battle data, not the battle AI's visible enemies, so a
defender that leaves the battle AI's explored fields is no damage. The count looks at each unit, not
at the side's sum, because a defending side heals within a battle: Remedy (+5 hit points) and
Healing Water (to full) are combat spells, High Prayer heals its target by 5 in a tactical battle,
and Life Stealing gives 1 hit point for each strike that does damage. A heal on one defender
therefore does not hide the damage on another. A heal that restores the same unit to its value at
the last count reads as no damage for that unit. The guard has a cost: an army with a positive shot
value and a low damage rate, whose shots miss, are stopped by the wall, or are undone by heals on
the units they hit for 3 rounds in a row, leaves although it still reaches a defender. The number
is the approach window's. It mirrors the original's fast battle, which ends after an idle round
(`FastBattle.ExecuteCombatRound`), where a tactical battle has no such end. Every heal is paid from
mana or casting points, which a battle does not restore, or from the attackers' hit points, so the
heals add a bounded amount to the hit points a staying army has to take away (a human defender with
the spell cheat is the exception, and that human chooses a longer battle). A staying army either
keeps hurting a defender or leaves 3 rounds after its last damage (after round 6 when it deals
none), and the battle ends by flight, by the death of the last defender (the wall is not a conquer
object), or by the death of the shooters. Every unit without a stay leaves through a flee location
in its own turn, because the flee move outranks every other move (`AoWTC.pas` 1993 to 2003).

**Auto-resolve** (issue 415 item 4, the owner's ruling of 2026-12-02). The original's fast battle
refuses a walled city with `crCannotBreachWall` while no attacking unit is a siege object, that is a
unit with wall breaching, wall passing or a castable wall spell (`TFastCombat.ValidateWallBreaching`,
`AIGroup.pas` 7256 to 7265, and `UpdateWallSiegeObjectRegistration`, 6809 to 6814). It asks again
before each round (`AIGroup.pas` 7326). The port's `FastBattle.ValidateWallBreaching` also lets the
battle go on while an enabled, unlocked attacking unit has a combat ability that damages an enabled
defending unit across the wall situation between them (a ranged attack of medium or long range, or a
flier), or a combat spell that does so and that the fast battle can cast now: the spell cheat, or a
known spell the caster can cast instantly (casting points and mana), and no human caster with a
strategic cast in progress (`SpellCastingAbility.FastBattlePrefetchCombatCommands`, `AoWAb.PAS` 4588).
Melee and touch attacks give no damage across a wall (the wall situation in
`StrikeAbility.FastBattleGetDamageValues`, and `TouchAbility.CanTouch`), so a melee-only army still
gets `CannotBreachWall`. The fast round already resolves shots over a wall (`RangedAttackAbility`, with
defense +2 for a target behind it), and the battle ends as any fast battle ends: a side with no
undestroyed conquer object, or an idle round past the round distance (`FastBattle.ExecuteCombatRound`).
The strategic AI's predictor still refuses a walled target it scores `CannotBreachWall` (section 8).

**Emulation.** Under the gate's emulation switch (`AOW_EMULATE_ORIGINAL_BUGS=1`,
`GateSwitches.EmulateOriginalBugs`) every rule of this section keeps the original's: the tactical entry
refuses with `CannotBreachWall` (`TacticalBattle.ValidateWallCombat`), no unit stays in a siege, and
the fast battle keeps the siege-object rule.

| layer | handling |
|---|---|
| product tests | `ForcedTacticalCityTests` starts the battle for a ranged-only, a melee-only and a hero-only attacker, and `UnderEmulationARangedOnlyAttackOnAWalledCityCannotBreachTheWall` pins the original's refusal under the switch. `SiegeBattleTests.AnAutoResolvedRangedAttackAtAnUnbreachableWallIsFought` runs the game's fast battle on the installed game with the emulation switch off (the shooter hurts the defender) and on (no battle, as in the original), `AnAutoResolvedSpellOnlyHeroAtAnUnbreachableWallIsFought` does the same for a hero whose only damage over the wall is a castable spell, `AnAutoResolvedSpellOnlyHeroWithNoManaCannotBreachTheWall` refuses the same hero without mana, and `AnAutoResolvedMeleeAttackAtAnUnbreachableWallCannotBreachIt` pins the melee case. `SiegeBattleTests` also runs whole tactical battles on a map generated from the installed game: a ranged attacker shoots and the battle ends, and in a mixed army the melee unit, whose own damage evaluation found the defender behind the wall, gets the flee move and flees, the shooter shoots and the battle ends. `SiegeAttackTests` pins the unit rule: a shot at a defender with a positive value keeps the shooter in any round, a walk into range keeps it in rounds 1 to 3, a shot with no value after the path or at the wall or an own unit keeps no unit, 3 rounds without damage after the approach rounds end every stay, a defender that leaves the visible enemies is no damage, a heal on another defender does not hide the damage, and under the switch no unit stays |
| oracle, scenarios, frames | emulated. The `magic` oracle scenario reaches the auto-resolve rule. On day 16 the AI army of seat 5 attacks a walled city whose only siege object is a summoned Wall Climbing unit (token line 667, `ArmyCombatMoveTokenEvent`). The original fights 3 rounds, the wall climber dies, the siege-object test fails before round 4, and the battle ends with `CannotInflictDamage`. The port fights on, because the army's hero can still shoot over the wall, so the random stream and the later days differ (the gate of issue 415 bisected it: with the original's rule the trace equals the baseline). This is not issue 409's pattern: the army held a siege object when the AI chose the target. No compared run starts a tactical battle at a walled city today: the stock game runs a battle between two AI players as a fast battle (`MoveT.PAS` 2696 to 2712), and the forced-tactical modes start a battle only where the game finds a defender (issue 413). The emulation keeps a later recording of such a battle comparable |
| persistence | unaffected: the change adds no stored state |

## 8. Wall passing is one rule, the wall's own, and the predictor counts living attackers (issue 409)

**Original.** Wind Walking gives a unit the flying move type (`TAbilityOwner.GetAbMoveTypesAll`,
`Ability.PAS` 1882 to 1886, for abilities 1, 165 and 59). A standing city wall answers a move onto
its hex by name for Flying, Pass Wall and Wall Climbing (the no-overlay column of the move point
table), refuses Floating (59) by name, and otherwise reads the wall column (overlay 8) of the unit's
table at the wall hex's terrain (`TCityWall.CanMoveOn`, `CityWall.pas` 155 to 176). Only the flying
template fills that column, and only on terrains 0 to 5 (water to wasteland). It is -1 on Ice, Lava,
UndergroundWater, Dirt, UndergroundIce and Coast. Dirt is the underground floor, and the battle map
copies the city hex's terrain to the city. So a Wind Walking unit crosses a standing wall of a city
on grass, as a flier does, and does not cross one underground. The battle AI does not know Wind
Walking at all. Its list of units that clear the flee flag names abilities 1, 36, 66 and 117 only
(`AoWTC.pas` 1750 and 1859), and its path checks name Flying, Wall Climbing and Pass Wall only
(`AoWTC.pas` 926 to 928, 1382 and 1546). The strategic predictor and the fast battle read wall passing
from `GetWallCombatFeatures` (`Unit.PAS` 181 to 184), which takes abilities 1, 165, 36 and 66 on any
terrain. So a Wind Walking army that the strategic AI sent against a walled city on the surface fled
in round 1 of a tactical battle although its unit flies over that wall. A tactical battle with an AI
attacker comes about when a human defends, so the original showed this only in games with a human,
and rarely. This is the cause of issue 409 that the code shows. The stall26 record of cmp96 does not
show it: that battle is the empty walled city of issue 413, with a breaker.

A second defect sits in the predictor. `TCombatPredictor.CanPassWall` asks every troop in its list
(`CombatPredictor.pas` 398 to 412), so a Flying defender and a Flying attacker that the wall phase
killed both count as an attacker over the wall, and `FinishCombat` scores a victory that no living
attacker can take (`CombatPredictor.pas` 430 to 432).

**Port.** `CityWall.StandingWallMoveCost` states the wall's rule once, with the troop, its move point
table and the wall hex's terrain, and `CityWall.CanMoveOn` uses it. `CityWall.CanCross` asks it with
the troop's own table, and every reader of wall passing asks `CanCross`: the battle AI's flee clears
in phases 1 and 2 (at the battle location's terrain), its three path checks (`BattleAI.MakeTerrainPath`
and the two detour searches of `CheckUnit`, at the path hex's terrain), the strategic predictor's
`CanPassWall` and `CombatPredictorUnit.UpdateWallTargets` (at the city hex's terrain), and the combat
unit's wall features (`CombatUnit.UpdateWallCombatFeatures`, at the battle location's terrain), which
the fast battle's siege registration and its strike, touch and self-destruct wall checks read.
`CanPassWall` also counts only a living attacker (side 0, hit points above zero). The predictor prices
combat abilities only: spell casting is an enhancement in the original and in the port (`AoWAb.PAS`
4444), so a hero's spell adds no predictor damage, as in the original. Under the gate's emulation
switch (`AOW_EMULATE_ORIGINAL_BUGS=1`, `GateSwitches.EmulateOriginalBugs`) every reader keeps the
original's: the battle AI's names, every troop in the predictor's list, and `GetWallCombatFeatures`.

| layer | handling |
|---|---|
| product tests | `SiegeBattleTests.AWindWalkingMeleeArmyCrossesAWallOnlyWhereTheWallLetsItOn` runs whole battles on a generated map: a melee unit enchanted with Wind Walking crosses the wall of a city on grass and wins, flees from a city on Dirt, and flees from the city on grass under the emulation switch, as in the original. `SiegeAttackTests.ThePredictorCountsTheWallPassingOfATacticalBattle` scores a wall-only target for Wind Walking, Flying, Wall Climbing, Pass Wall, Floating and a plain melee unit, and `TheWallTerrainDecidesWhetherAFlyingMoveTypeCrosses` scores Wind Walking on grass and Dirt and Flying on Dirt. `FloatingRefusesTheWallUnlessANamedAbilityCrossesIt` pins the order of the wall's tests: Floating refuses a Wind Walking unit, and Flying wins over Floating. `AFlyingDefenderLetsNoAttackerOverTheWall` and `AFlyingAttackerThatDiesInTheWallPhaseLetsNoAttackerOverTheWall` pin the living-attacker filter with the emulation switch off, and the original's victory with it on |
| oracle, scenarios, frames | emulated. The `kin-slayers` scenario reaches the predictor filter: with it, its third-turn state and frame differ from the original (AI armies on fields 1823, 2152, 2209 and 2277 take other moves), and with the original's reading they match (the gate of issue 415 bisected it). The battle AI and the fast battle's wall features keep the original's reading under the switch as well |
| persistence | unaffected: the change adds no stored state |

## 9. A leftover item whose library is gone ends before placement (issue 334)

**Original.** `TItem.UpdateFromLibrary` calls `Free` when the library source is missing and the item has no owner (`Army.PAS` 4381). `TItemControl.RegisterItem` (`Diplomacy.pas` 2186) calls `TItem.Activate`, which runs `UpdateFromLibrary` and then writes the activated flag into the freed item (`Army.PAS` 4335). `PlaceOnMap` at `Diplomacy.pas` 2187 calls virtual `SetOwner` on it, and `Item.Release` at `Diplomacy.pas` 2188 runs on it again. That is a use after free. The old port left the freed item in a bag that `FindItem` cannot see, so no hero picks it up until a later load registers it.

**Port.** `Item.Activate` returns once `UpdateFromLibrary` has ended the item, and it does not mark that item activated. `ItemControl.RegisterItem` returns once activation has ended the item. The leftover loop in `ExecuteSelection` skips `PlaceOnMap` when the copy has ended. `DisposeIfUnheld` on the next line then does nothing. Scenario start finishes, the copy is gone, and no bag is created. `ExecuteSelectionMissingLibraryLeftoverEndsAndCreatesNoBag` pins that path.

| layer | handling |
|---|---|
| product tests | `ItemLifetimeTests.ExecuteSelectionMissingLibraryLeftoverEndsAndCreatesNoBag` runs `ExecuteSelection` on an activated day-0 map with one leftover whose library is missing, and pins that the copy ends and no bag is created |
| oracle, scenarios, frames, persistence | unaffected: no compared run transfers a leftover whose library source is missing |

## 10. Sound effects pick their sample from a generator of their own (issue 417)

**Original.** `TFID.Play` picks one of a sound effect's samples with `Random(Count)`, a draw from
the global `RandSeed` (`Sound.pas` 1063 to 1076). The AI draws from the same seed. A move sound
plays only on the animation frames that map to a sound slot, while the moving army is watched, so
the number of draws depends on the frame and speed counters of the unit's image sequences, on the
address that offsets the frame and on the view, none of which a save holds. A game resumed from a
save therefore drew a different number of times than continuous play, and the AI's next draw
changed. Draw-time sounds, such as the selected unit's sound in `UnitHexSprite.Show`, draw at the
rate of the screen.

**Port.** Every sound pick takes `SoundRandom.Pick`: Delphi's algorithm on a seed of its own,
which `GameEngine.Create` sets to 0 on its thread and which only sound picks advance. The picks
are the two `SfxSequence.Play` overloads and six picks outside them: the explosion sample of Fire
Storm (`FireStorm.UpdateStorm`, which runs in the game path of every host), of a razed structure,
of Anarchy and of Animate Ruins, the delay of the prisoners' join sound, and the song a windowed
host picks when a tactical battle opens (`CombatMapEvents.CombatMapActivateMap`). A sound changes no
game state and no save. In the headless host the AI's draws therefore no longer depend on which
sounds played. Other draws from `RandSeed` remain, and some of them run in every host. The frame
handlers of the effect sprites draw from it on every frame in every host, the headless host
included: `WorldEffectHexSprite.NewFrame` after a Water Mastery, Earth Mastery, Crusade, Spell
Ward, Hatred or Harmony cast, and in a tactical battle `BattleEffectSprite.NewFrame` and the move
indicator of `TacticalBattleUnitHexSprite.NewFrame`. No save holds a strategic effect sprite
(`StrategicMap.Effects`), so while one is active a headless run's AI draws depend on resumption and
on how many frames the watched moves take. A windowed host also draws from `RandSeed` and sets it
while it draws: the water animation (`WaterHex.ShowDynamic`), the random modes of
`ImageSequence.GetFrameIndex`, `City.Show` and the spell animations draw from it, and
`BirdsViewHexSprite`, `ConcealAreaHexSprite`, `WatcherHexSprite`, the Air, Death and Fire Mastery
spells and Fountain of Life set it without restoring it. The AI draws without a reseed
(`AIPlayerControl.RollGroupBehavior`), so its draws still depend on what was drawn. Issue 457
moves those draws and writes onto a presentation generator, the frame handlers included. Under the
switch every pick draws from `RandSeed`, as the original does.

| layer | handling |
|---|---|
| product tests | `SoundRandomTests` pins both sides of the switch: the port pick leaves `RandSeed` alone and repeats after a restart, and the emulated pick draws from `RandSeed`. `EverySoundPickInTheGameTakesTheSoundGenerator` reads the IL of every product assembly and fails on a method that both draws from a game generator (`Random` on any receiver, a `RandSeed` write, `System.Random`) and plays a sound (an audio type's `Play` members and the product's `Play` wrappers such as `PlaySfx`), unless an allow list names the method and why it stays (the draw chooses and times no sound, or issue 457 moves it). `TheSoundDrawScanFlagsEveryShapeOfASoundDraw` keeps the scan flagging one fixture method per shape of a sound draw. The scan is the only guard of the six picks outside `SfxSequence.Play`. It does not see a draw inside a callee that returns a sample or a delay |
| oracle, scenarios, frames | emulated: the oracle runner and the frame verification harness start each host with the switch, because the scenario runs and the native references drew the move sounds from `RandSeed`. The token trace baselines record those draws |
| port rules in the oracle layer | not emulated: the oracle layer also plays one scenario without the switch, five times, and requires equal token traces from runs in one process and in two, after unrelated identity hashes, and with a viewport that watches and sounds other moves (`testing.md` section 3.3). It fails when a sample pick that a watched move selects draws from `RandSeed`, today the move sound through `SfxSequence.Play`. It runs no drawing code and reaches no other sound pick. A control runs the first and the narrow run again with the switch and requires their traces to differ, so the pass fails once the scenario no longer has such a move |
| segment replay of a recording (issue 343) | not in the gate yet. When it joins the gate, it runs without the switch, because it compares continuous and resumed play of the port. With the switch the move sound draws from `RandSeed` again, on frames that unsaved sequence counters select |

## 11. A lower player's spell page forgets the higher pages (issue 456)

**Original.** The spell book keeps the page each seated player last opened in `FPlayerPages`, a
`TDoubleItemList` (`AoWSpellBook.pas` 151). `SpellBookCreate` sets the list default to spell type 2
and page 0 (`AoWSpellBook.pas` 201 to 203), the Global page. While the book is not in combat,
`UpdateSpellPages` sets the count to the seated player index plus one and writes that slot
(`AoWSpellBook.pas` 626 to 628). A shorter count drops every higher index. The next read of a
missing slot is the default (`AoWSpellBook.pas` 536 to 537). Storing a lower player's page forgets
every higher player's page. The list is UI memory and is not in a save.

**Port.** `PlayerSpellPages.Remember` writes only that player's slot. A gap grows as the Global page
0. `Recall` of a player who has no stored page returns the Global page 0. Under the gate's emulation
switch (`AOW_EMULATE_ORIGINAL_BUGS=1`, `GateSwitches.EmulateOriginalBugs`) a remember of a lower
player drops every higher player's page, as the original count did.

| layer | handling |
|---|---|
| product tests | `PlayerSpellPageTests.RememberKeepsAHigherPlayersPage` stores player 0, then player 2, then player 0 again, and player 2's page remains. `EmulationForgetsHigherPagesWhenALowerPlayerIsStored` drops that page under the switch. `EmulationRefillsAForgottenPage` remembers player 2, then player 0 under the switch, then player 2 again, and the gap stays the Global page 0 until that later remember stores page 7. `ANeverStoredPlayerRecallsTheGlobalPage` returns the Global page 0 with the switch off and on |
| oracle, scenarios, frames | emulated. The hosts start with the switch, and a spell book opened in a compared run keeps the original's forgetting. The page list is not part of a save |
| persistence | unaffected. The change adds no stored state |

## 12. Sort keys compare by wrapping subtraction (issue 456)

**Original.** `CompareDoubleItemBAscending` returns `Item1.B - Item2.B` and
`CompareDoubleItemBDescending` returns `Item2.B - Item1.B` (`Engine.pas` 5292 to 5305). Delphi
integer subtraction wraps. `int.MaxValue - int.MinValue` wraps to -1, so that pair sorts the
opposite way from a non-wrapping comparison. `DiplomaticAction.Day` is a persisted `Int32` with
no range check on load, and `ListIdealPeaceWarPlayers` subtracts it from the map day before the
sort. A save can present the overflowing pair.

**Port.** `SortDelphiAscending` and `SortDelphiDescending` compare with `int.CompareTo` when the
emulation switch is off. Under the switch (`AOW_EMULATE_ORIGINAL_BUGS=1`,
`GateSwitches.EmulateOriginalBugs`) they use the same unchecked subtraction, `key(left) - key(right)`
ascending and `key(right) - key(left)` descending. The two wrappers cover every key sort that
replaced `DoubleItemList` and `QuadItemList`, present and future. `RecordList` keeps its own
compares. The quicksort itself is unchanged.

| layer | handling |
|---|---|
| product tests | `WrappedSortExtremeKeysFollowTheSwitch` sorts `int.MaxValue` then `int.MinValue` ascending and descending with the switch off and on. `WrappedSortDeclareWarDaysSplitPeaceAndWar` builds the three-player save input: map day 0, declare-war days 2147483619 and 2147483618, and checks the peace and war lists under both switch states |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so a save whose action day overflows sorts as the original does. The gate scenarios hold no such day, and the switch still keeps the order |
| persistence | unaffected. The stored day is the same integer. The comparison runs during play, not during a load |

## 13. A troop retires where it leaves play, also while a predictor names it (issue 334)

**Original.** A combat predictor holds a troop by count. `Setup` calls `AddRef` (`CombatPredictor.pas:22`) and the destructor calls `Release` (`CombatPredictor.pas:13`). `DeleteUnit` then adds that troop's strength. An AI group keeps a dead transporter the same way (`AIGroup.pas:6393`). `TProductionSettings.Clear` (`Structur.PAS:135`) releases the settings hold and nulls `FUnit`. A unit an army already holds stays alive, because the army's count is still above zero.

**Port.** Package 5 retires a troop where it leaves play, through `Troop.RetireForLeavePlay`, also when a combat predictor still names it. The predictor and the other AI caches treat a retired troop as gone. `PruneDepartedUnits` drops the slot and reads no strength. This is the same correction package 3 made for those caches. A dead unit kept in a prediction is a bug of the original. The method is the whole rule, so a later switch to a predictor holder pin replaces that body. The covered oracle is equal. The window is a reader that uses a stale predictor between the death and the next reset, on seeds the oracle does not cover.

`ProductionSettings.Clear` is a separate correction, not that window. `ProduceUnit.Complete` places the unit, and `GroupProductionProduced` adds it to an AI group when the leader is within two hexes, before `Clear`. The first package 5 `Clear` retired that placed unit, so scenario `small` lost a live `TUnit` (army 53, resource index 180) on day 3. `Clear` now drops the field and calls `RetireForLeavePlay` only when `Owner` is null. A placed unit stays in the army and in its group.

When the last unit leaves a live map army, `ArmyHexSprite.ArmyUpdated` disposes the sprite and that disposes the army, re-entering `Army.Clear`. The original destructor calls `BeginUpdate` first, so the re-entered clear does not fire the update again. The last unit is already gone, so the re-entered loop body does not run, and the destructor then frees the child list. The outer clear's trailing child clear reads that nil list. The port skips that trailing `ClearChildren` once `IsDisposed` is set. The units were already detached from the end down to the last one. The guard does not change that order.

A disband retires only when `Owner` is null after the place branch. The `SetPlayer(Independent)` branch keeps a single-unit army that has no hex sprite. `HeroList.Clear` retires a hero or leader with no live holder, and the list being cleared is not that holder. It drops a disposed child and removes a child that retire left on the list. Animate and Resurrect lists hold registered heroes and take no new dispose. `CampaignTransferSettings` owns the leader it is handed. The join dialog's default button hands its leader to the settings and takes a fresh leader, so each leader has one owner. `Clear` and a replacing `SetLeader` retire a non-scope leader when no live holder remains, and an open operation pin defers that dispose. A scope leader still ends through `DiscardScope`. `CampaignJoinDialog` retires a leader it still holds and leaves a leader it handed to the transfer settings. `HeroLibrary.Clear` uses that same holder test and retire, then drops a disposed child and removes a child that retire left on the library. `HasLiveHolder` also counts a hero listed in an engine pack hero library other than the node being cleared. An exploration defender the site army refuses retires. A possessed replacement `Army.Validate` cannot add retires too. The original leaks that replacement (`Army.PAS:801`). A combat-move merge into an activated army retires a troop the destination refuses, because `SetOwner` has already cleared the old owner. `AddUnitSelection` and `AddUnits` retire a troop when an inner add returns false. The transporter branch of each pre-check tests capacity only, so an activated army can still refuse a boat on terrain or on count after that pre-check returns Ok. `SetOwner` has already cleared the old owner. The original leaves that boat alive and out of both armies (`Army.PAS` `AddUnitSelection`). The port ends it. Saves stay equal because the boat is absent from army state in both builds. The join dialog stores its fresh leader before it calls `SetLeader`, so a throw while the settings end the previous leader leaves the two fields on different leaders. `Troop.EndCreationHold` is the end of the creator's hold. It retires a troop that has no owner, no battle pin, and no holder pin. `Troop.Place` detaches the troop from a sprite army that failed to add or place it before that sprite is disposed, so a later hex of a scan can still place the troop. `Leader.Activate`'s missing-player catch retires a leader with no live holder, and an open operation pin defers the dispose until the pin releases. `CombatUnit.SetUnit` is the one caller that passes `heldBattlePin: true` to `RetireForLeavePlay`.

| layer | handling |
|---|---|
| product tests | `FiveSiteTroopDisposalTests` pins the leave-play ends, a placed production unit that stays in its army and group, an ownerless production unit that retires, a single-unit disband that stays in its army, an ownerless hero that a load clear disposes once, and a leader the activate catch leaves in play when an owner, a battle, or a list still holds it. The same class pins a scan that places on the next hex after the first hex fails, a dropped unit and a mastery cast and a campaign copy that end when no hex accepts them, a non-scope campaign leader that `Clear` and a replacing `SetLeader` retire, a join dialog that retires a leader it kept, a second default hand-over that leaves a live leader in the settings and a live leader in the dialog, an exploration defender the site army refuses, a library-listed leader the activate catch leaves in play, a holder that defers dispose while a pin is open, a transporter an activated army refuses inside `AddUnitSelection`, and a possessed replacement `Army.Validate` cannot add |
| oracle | equal: 239/239 saves and 14/14 traces (`check-ypsgobuo`, hash `99c81ffac3362175`, and earlier `check-mud9o_4t`, `check-kv5b751p`, `check-f5oz03ki` and `check-9x5jx_3x`). The stale-predictor window sits outside the covered seeds |
| persistence, scenarios, frames | unaffected: `check-ypsgobuo`. Persistence passed. Scenarios kept 92 states and 92 frames equal. Frames kept 102/102 pixel-identical, with 61 states and 7 dialog saves equal |

## 14. A ready unit spell credits one current per-target cost (issue 470)

**Original.** `TUnitSpellCaster.CanCast` (`Spells.PAS` 947 to 980) takes `GetRequiredMana` and, when the hero's prepared spell is ready and is this spell, subtracts `FBaseManaCost`. `GetRequiredMana` is `CastingMana` times the selected targets. `CastingMana` (`Hero.PAS` 2098 to 2101) is the base cost, doubled while the spell's sphere is doubled. Earth Mastery doubles Air (`GlobalEnchantmentSpells.pas` 1851). Wind Walking is Air and its shipped base cost is 44, so the doubled cost is 88. `ExecuteStartCasting` (`Hero.PAS` 1876 to 1896) stores that doubled figure in `FCastingProgress` and takes it from the player at the start. On the ready turn the check subtracts only 44. With Spell Casting V the hero has 12 points left, and 44 is above 12, so the cast is refused with the channeling-points message. The dialog still prints the full required mana and colours it from `CanCast`.

**Port.** `UnitSpellCaster.CanCast` credits one current per-target cost, `CastingMana` of the spell being cast, when the prepared spell is ready and is that spell. The queued token stores that same current cost. The first successful target charges nothing. Each later successful target charges that stored cost. The gate asks for the current cost times one less than the selected count. That is what the token charges when every selected target succeeds.

The owner's ready turn is Wind Walking under Earth Mastery, Spell Casting V, progress 88, 12 points left, and player mana 412. One target asks for 0 and the token charges 0. Two targets ask for 88. Three targets ask for 176. Spell Casting V stores at most 50 points, so the two-target and three-target casts stay refused. An undoubled spell whose current cost is also 88 asks for 0, 88, and 176 the same way.

A sphere that becomes doubled after the start does not leave an increase due. Preparation stored the undoubled cost. One target on the ready turn still asks for 0 and the token charges 0. A sphere that stops being doubled is not covered by the larger stored charge. One target still asks for 0 and the token charges 0. Two targets ask for one current cost. On the owner's ready turn that cost is 44, and 44 is above the 12 points left, so the cast is refused with the channeling-points message. The next turn restores 50 points. 44 is within 50, the cast passes, and the token charges exactly 44.

The dialog still prints the full required mana. Its colour and the cast button follow `CanCast`. Readiness is still the progress stored at the start. The emulation switch stays off. No compared driver reaches this check. The dispel trace uses `DisjunctionSpellCaster`, which already adds `CastingProgress` to the player's mana.

When the listed spell is the hero's prepared spell and the preparation is ready, `CastingTurns` returns 0, so the spell book entry reads instant where the original formula returns 1 for the owner's ready Wind Walking and for a ready spell whose live cost rose after the start.

| layer | handling |
|---|---|
| product tests | `PreparedUnitSpellCastTests` processes the queued token. Unchanged doubled and undoubled one-target casts ask for 0 and charge 0 (mana 412, points 12). Two targets at an unchanged cost of 20 ask for 20 and charge 20. Doubling gained after the start still casts on the ready turn and charges 0. Doubling lost with one target charges 0. Doubling lost with two targets refuses at 12 points and, at 50 points, passes and charges 44. The dialog keeps the full required-mana label, and its colour follows `CanCast`, including that refusal |
| oracle, scenarios, frames | unaffected. No compared driver reaches this check. The dispel trace uses `DisjunctionSpellCaster` |
| persistence | unaffected. The stored progress, the prepared spell id and the player's mana are written the same way |

## 15. Pictures draw from a generator of their own (issue 457)

**Original.** A picture draws with `Random` on the global `RandSeed`, the same seed the AI draws from. The draws are frame handlers, water and transition frames, spell and effect pictures, blood and decay, and the two city and production previews of a battle map. A preview calls `RandomBattleMapGenerator.RandomMap` with a null battle and leaves the seed unrestored. `RollGroupBehavior` draws `Random(10)` and does not reseed, so a picture that ran first changes the next group behavior. A load sets `RandSeed` from `DefendersSeed` at the end of `StrategicMap.PersistFields`. The hex sprite set is read earlier in that method. The hexes are built in `PersistChildren` after the assignment. The network sync value is `DefendersSeed`. During play only `StrategicMap.Random` writes it.

**Port.** `PresentationRandom` is Delphi's algorithm on a seed of its own. `GameEngine.Create` sets that seed to 0 on its thread, after `SoundRandom.Restart`. Only picture draws advance it. Draw is the verb for a picture and Pick stays the verb for a sound. Under the emulation switch a picture draw and a picture seed write use `RandSeed`, as the original does, and a preview leaves both seeds unrestored.

In port mode a presentation draw reads the picture seed. `CityScreen.ShowCity` and `ProductionScreen.ShowPlace` build the preview through `PresentationSeedGuard.ProtectGameSeed`, which saves `RandSeed` and `DefendersSeed` and writes those saved values back. The write of `RandSeed` stores the value the guard read. The real battle call of `RandomMap` stays unrestored. Blood, the decay comet horizontal speed and angle, and corpse pictures in `TacticalBattleUnit.ExecuteDamageCore` and `MakeHitBlood`, and the direction draw and the horizontal speed in `TacticalBattleCorpseHexSprite.EndResurrection`, draw from the picture generator. The decay comet vertical speed draws from `RandSeed`, because it sets the arc point count. The GeyserWater spawn count and each particle vertical speed in `EndResurrection` draw from `RandSeed`, because they set the arc point count. The two resurrection reseeds and the combat actions stay on the game seed.

The windowed host creates the form and runs it on the thread of `Program.Main`. `SdlDisplayHost.OnThread` throws when a display call is off that thread. `SdlDisplayHost.Present` expands each 555 row on that same thread and does not call `NewFrame`. The headless host creates the engine and calls `map.NewFrame` on the thread of `Program.Main`. `FrameFixture.Run` builds the form and calls `form.Run` on that same thread. `GameEngine.Create` restarts the picture seed. A world-map load restarts it again at the start of `StrategicMap.PersistFields`, before the hex sprite set is read, and once more beside `RandSeed = DefendersSeed`, before `PersistChildren` builds the hexes. Two loads of one save in one process therefore build the same pictures. Emulation draws from `RandSeed`, so those restarts leave emulation unchanged. The converter does not call `GameEngine.Create` and does not load a world map through `StrategicMap.PersistFields`, so its draws stay on the picture seed with no load restart. Draws before `GameEngine.Create` are the registry prototype hexes in the module initializer and resource loads. They advance the picture seed from 0 in a fresh process, and the create restart sets it back to 0. Only pictures change. A test that compares two load paths sets the picture seed at the start of each path.

Two picture bytes differ from emulation by design. `ImageSequence._imageIndex` in a resource payload, and `Animation.FrameCounter` when `CityTargetSpell.PlayDefaultCityEffects` set it, follow the picture seed in port mode. Game saves do not store that seed.

A draw whose value sets an effect path point count, a spawn count, an effect `Done` or `Frame`, the emptying of an effect list that gates a token, an action or a rule draw, or the count of a later game-seed draw, stays on the game seed. That list is the combat effect list. The original call is `Random` on `RandSeed`. An angle, a horizontal speed, an offset or a colour that sets no count stays on the picture seed. Path geometry sets `Done` and token release for every ranged strike. The `ActionDone` pulse fires once per completed strike animation. The spell delay draw runs once per delay cycle of four to six executions during the tail wait after the last strike, and path geometry sets that draw count only in the spell tail. In port mode that draw ends with the last strike (section 230). The speed and the angle of the comets of Mind Decay set the length of their paths, so they are drawn from the game seed too (section 230). The effect frame handler runs once per game frame, on the same thread as `Present`. Token order stays the queue order. The strategic effect list is the exception. Its readers are the disposal sweep in `StrategicMap.UpdateEffects`, `Dispose` and `AddEffect`. No token, action or rule draw waits on that list, so a world-effect spawn count or vertical speed stays on the picture seed.

The AI does not follow drawing, frame rate or effect sprites. In port mode a pick that writes a stored field draws through `StrategicMap.Random`, and `RollGroupBehavior` does the same, so the draw consumes `DefendersSeed`. The emulation switch keeps the direct `RandSeed` draw.

A terrain resource pick splits on the step that runs it. `TerrainMapObject.TerrainResourcePick` draws through `PortRandom` inside a synchronized step, so a stored terrain change in play consumes `DefendersSeed` in port mode. A pick outside a synchronized step draws `RandSeed`, as the original does in `Terrain.pas:89`, `Terrain.pas:114` and `Terrain.pas:154`, and the preview guard in `PresentationSeedGuard.ProtectGameSeed` restores that seed after the picture. The city and production previews build terrain outside a synchronized step, so their picks take the `RandSeed` branch and leave both seeds in place.

`GameEngine.CreatePreviewHsm` runs through `PresentationSeedGuard.ProtectPreview`. Port mode restores `RandSeed` and the picture seed after every preview read, including the file dialog, campaign setup, faction selection, map setup and e-mail validation callers. Emulation leaves the original writes in place. `Structure.CanRaze` generates its prediction defenders through `ProtectGameSeed`, so a raze query leaves `RandSeed` alone in port mode.

`CombatViewer` owns one private replay seed from `Initialize` until `Finalize`. Every viewer entry that executes or shows recorded actions swaps the current replay seed into `RandSeed` and `DefendersSeed` and opens a synchronized span. During that span `StrategicMap.Random` continues from the current `RandSeed` instead of restarting from `DefendersSeed`, then writes the result back to `DefendersSeed`. Direct and map draws therefore share one stream across actions and viewer calls. Each exit saves the replay seed and restores both live seeds, including an exception exit. A `SetPosition` jump or an `Update` tick continues the same stream. A new `Initialize` starts a new replay stream from the live `RandSeed`. The null-map branch guards direct draws without opening a span. Emulation runs the viewer code directly.

| layer | handling |
|---|---|
| product tests | `PresentationRandomTests` pins the port draw, the emulated draw, the tremors frames, the view-sprite and mastery writes, the guarded city preview, the damage pictures, the hatred frames followed by `RollGroupBehavior`, and two loads of one save. `PreviewsOutsideSynchronizationShowNoInvalidRandomMessage` builds a guarded preview at every structure, production place and bridge of the played save in both modes, places the overview units of each city and production place after the guard as the city and production screens do, and asserts no invalid message, and in port mode asserts that each preview leaves `RandSeed` and `DefendersSeed` in place. `FindTerrainResourceOutsideASynchronizedStepDrawsTheGameSeed` and `FindCompatibleResourceOutsideASynchronizedStepDrawsTheGameSeed` pin the unsynchronized terrain pick. The reverse IL scan fails on a seed site missing from the rule list, on a stale entry, and on a listed method whose game-seed operation count moved. The forward walk starts at Show methods, every delegate constructed in presentation code, toolkit and map input overrides, and every public `MainForm` method. It fails when one of those roots reaches a rule draw without a presentation guard, and it fails when a root reaches a synchronized-stream draw that its allow entry does not cover. `SelectingAnotherSaveLeavesBothSeedsToTheSwitch` drives the file-dialog preview in both modes. `RazePredictionLeavesRandSeedToTheSwitch` checks the prediction guard. `CombatReplayLeavesTheLiveRuleSeedsToTheSwitch` replays two random actions through `SetPosition` and `Update`, checks their sequence, and checks the live seeds and invalid-random messages. `SlowCombatActionsAcrossTicksDrawOneSequenceAndLeaveLiveSeeds`, `MixedDirectAndMapDrawsUseOneReplaySequence`, and `SetPositionFollowedByUpdateContinuesOneReplaySequence` pin the continuing stream across ticks, draw forms, and viewer calls. `ReplayExceptionRestoresLiveSeeds` checks the exception exit. `PersistEquivalenceTests`, `ResourcePayloadTests` and `PersistCorpusTests` set the picture seed per load path. `SweepConstructionTests` sets it around construction, beside the game seed |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so a compared run draws these timing calls and the other pictures from `RandSeed` in the original order |
| port rules in the oracle layer | not emulated. Timing draws call `Random` on `RandSeed` in port mode, the same call the original makes. A stored port-rules trace that includes those effects moves when the recorded seed changes, and a rebaseline goes through the tools' own path |
| persistence | qualified. The game seed in a save is unchanged. `ImageSequence._imageIndex` and the city-effect `Animation.FrameCounter` are picture bytes and differ from emulation in port mode. The load tests set the picture seed per path |

## 16. The predictor's stale target scan subtracts the removed row's value (issue 493)

**Original.** `TCombatPredictorUnit.UpdateTargets` and `UpdateWallTargets` walk the cached target
list from the last row down. A row whose cpu id no opponent has any more is stale. The scan deletes
it and then subtracts the combat value it reads at the same index (`CombatPredictor.pas` 54 to 56
and 99 to 101). `TQuadItemList.Delete` moves the tail down one slot and leaves the vacated last slot
as it was (`Engine.pas` 5496 to 5503). When the removed row was not the last one, the read finds
the row that slid down, and the total loses that row's value instead of the removed one. When the
removed row was the last one, the slot still holds the removed row, and the total loses the right
value. The shipped binary has the same reads (`UpdateTargets` at 5572a6a9 to 5572a6b8,
`UpdateWallTargets` at 5572a7e1 to 5572a7f0).

**Port.** `CombatPredictorUnit.RemoveStaleTarget` reads the removed row's own value before
`RemoveAt` and returns it. Under the gate's emulation switch (`AOW_EMULATE_ORIGINAL_BUGS=1`,
`GateSwitches.EmulateOriginalBugs`) it returns the value at the index after the removal when a row
slid into it, and the removed row's value when it was the last row, as the original does.

The totals `CombatValue` and `WallCombatValue` have one reader, `CombatPredictor.Usefullness`, and
it reads them on a unit it creates for the call, whose target lists start empty. No stale scan runs
before that read. Before section 89, the wall rows all stored cpu id 0, so the wall scan removed
every row or none, and an empty list reset the total and rebuilt it. Emulation retains that behavior.
Neither difference reached a result in the oracle census. The fix keeps the cached totals right for
a later reader.

| layer | handling |
|---|---|
| product tests | `PredictorStaleTargetTests.TheStaleScanSubtractsTheRemovedRowOrUnderEmulationTheSlotAfterTheDelete` runs `UpdateTargets` over cached rows with stale rows first, last, two first, two last, and mixed, with the switch off and on. `AStaleScanThatRemovesEveryRowRebuildsTheTotal` removes every row, and the total is reset and rebuilt under both switch states. `TheWallScanKeepsRowsOrRebuildsThemUnderEmulation` pins the wall scan's corrected cache and its emulated rebuild |
| oracle, scenarios, frames | emulated. The hosts start with the switch. A census of the oracle layer (`check-k69eoq_9`, 14/14 traces equal) counted 286,750 stale target removals and 408,370 stale wall removals over its 58 host processes. Every one removed the last row, where both rules subtract the same value. Twelve of the fourteen scenarios reach that case, and `campaign_victory` and `campaign_heroes` remove no stale row. No compared run removes a row that another row slides into |
| persistence | unaffected. The predictor is not saved |

## 17. A multi-level ability holds the cost of each level once (issue 507)

**Original.** `TMultiLevelAbility.GetSkillPoints` (`AoWAb.PAS` 429) loops from the inherent level
down to 1 and reads `FLevelCosts` at the level on every pass, not at the loop counter. The sum is
the current level's cost times the level. `ExpandCost` charges the cost of the next level for each
step, so a hero that paid 5, 10 and 20 for three levels holds 60 points in the original count.

**Port.** `MultiLevelAbility.GetSkillPoints` adds the cost of each level from 1 to the current
one, 35 in that example. The shipped abilities cost the same at every level: Leadership 10 at its
one level, Spell Casting 20 at levels 1 to 5, Marksmanship and Vision 5 at levels 1 to 4, and
Transport nothing. The costs come from the constructors only. Both sums agree on every shipped
ability at every level, so only an ability with costs that differ by level reads a new total.

| layer | handling |
|---|---|
| product tests | `MultiLevelSkillPointsTests.RisingCostsAddEachLevelOnce` holds level 3 of costs 5, 10, 20 and reads 35. `ALevelWithoutAStoredCostAddsZero` and `LevelZeroHoldsNoPoints` pin the default and the empty sum. `ShippedAbilitiesGiveTheOriginalSumAtEveryLevel` checks that the two sums agree on the five shipped abilities at every level |
| oracle, scenarios, frames | unaffected. The compared runs use the shipped abilities, where both sums agree |
| persistence | unaffected. The points are computed, not stored |

## 18. A hunt group hunts a player when any target belongs to that player (issue 507)

**Original.** `THuntAG.HuntingPlayer` (`AIGroup.pas` 1457 to 1471) walks its target ids from the
last to the first and assigns the result on every pass, so the target at index 0 alone decides.
`TAbstractUnit.CanJoin` (`Unit.PAS` 1796) asks it whether a unit of a hunt group hunts the
player the unit asks to join. A later target of that player does not stop the join.

**Port.** `HuntAIGroup.HuntingPlayer` is true when any target is in play and belongs to the
player. Two writers fill the list. The Tornado spell (`GlobalTargetSpells.pas` 1776) creates a
new hunt group with one target. A raze defender group (`Structur.PAS` 1755 to 1763, port
`Structure.SetupRazeDefenderAIGroup`) adds every attacker that is not independent, from the last
unit of the attacking army to the first, so all its targets belong to one player. The hunt
control only deletes targets, and only when it passes through its state 0. The rules differ in
one case: the target at index 0 is gone, dead or independent, while a later target of that
player still lives. The original then lets a raze defender join the razing player, and the port
refuses. No compared run reaches a `CanJoin` on such a group: the oracle run with the fix in
(`check-2stt99k9`) keeps 14 of 14 traces and 239 of 239 saves equal, and scenarios and frames
pass. The emulation switch stays off.

| layer | handling |
|---|---|
| product tests | `HuntingPlayerTests.ALaterTargetOfThePlayerCounts` hunts targets of players 1 and 2 and answers true for both. `AGoneFirstTargetLeavesALaterMatch` puts a missing id at index 0. `OneTargetAnswersAsTheOriginal` pins the one-target and empty cases both rules share |
| oracle, scenarios, frames | unaffected. No compared run reaches a `CanJoin` on a group whose first target is gone while a later one lives (`check-2stt99k9`: 14 of 14 traces, 239 of 239 saves equal) |
| persistence | unaffected. The stored target ids are the same. A save can hold a raze defender list whose first target is gone, and it resumes under the port rule |

## 19. A join dialog lists only the units still in play (issue 507)

**Original.** `TJoinEventLog.ListJoinUnits` (`Diplomacy.pas` 80 to 91) passes `FindUnit` of each
stored id to `TUnitUserList.AddUnit` with no nil test. `AddUnit` calls `CanAddUnit`, which calls
the virtual `CanAddToList` on the unit, and a nil unit faults on its method table. `Validate`
keeps a missing unit valid on purpose, and the hero join and prisoners join logs wait in the event
queue (`TriggerExecuteEventLog`, `AoWHSMap.PAS` 1996) while earlier dialogs are open. A listed unit
that leaves play in that wait reaches `AddUnit` as nil. `THeroJoinDlg` reads the level, the name
and the face of the offering hero with no nil test (`aowMapEvents.pas` 676 to 686,
`AoWHeroJoinDlg.pas` 175), and faults the same way on a hero that left play.

**Port.** `JoinEventLog.ListJoinUnits` skips a unit that is no longer in play and drops its bit
from the returned selection mask. The higher bits move down one place, so each listed unit keeps
its own selected state. With every unit in play the mask is the stored selection. The hero join
dialog's `ValidateJoin` also needs the offering hero in play. A log whose hero left play hides the
dialog, as any invalid log does, and Accept no longer reads the gone hero's location. A hidden first
entry still makes the window visible, and the dialog closes on its first draw, as any invalid log's
does. A replacement entry whose validation fails does not re-show a visible dialog after the hidden
handler has cleared the join event. The differences are only where the original faults.

| layer | handling |
|---|---|
| product tests | `JoinUnitListTests.AGoneUnitIsSkippedWithItsSelectionBit` lists ids 21 to 24 with 22 gone and selection 0b0110, and reads units 21, 23, 24 with mask 0b010. `WithEveryUnitInPlayTheSelectionIsTheStoredOne` keeps mask 0xFF. `AHeroJoinWithItsHeroGoneHidesTheDialog` updates a hero join dialog whose hero is not in play and the window hides. `AHeroJoinWithItsHeroInPlayIsValid` keeps it valid with the hero registered. `OriginalDialogBugTests.HeroJoinDoesNotShowAClearedEventAfterAFailedReplacementLookup` starts with a visible dialog and checks that a failed replacement lookup leaves it hidden |
| oracle, scenarios, frames | unaffected. A compared run that reached the difference faults in the original |
| persistence | unaffected. The stored ids and selection are the same |

## 20. Auto in the campaign transfer clears the right-hand selection (issue 507)

**Original.** `TCampaignTransferDlg.AutoBtnClick` (`AoWCampaignTransferDlg.pas` 674 to 679)
calls `AutoSelect`, which clears the selected heroes, items and units and refills them by points
(`Diplomacy.pas` 1944 and 2065). The right-hand selection stays. `RemoveBtnClick` (line 569)
then reads the old slot in the refilled list. `TIntegerList.Get` returns the default 0 past the
count, so on a shorter list Remove deletes hero, item or unit 0, which the player did not choose,
or does nothing when 0 is not selected. On a list as long or longer it removes what now sits in
the old slot. The update handlers keep the old slot checked.

**Port.** `CampaignTransferDialog.AutoBtnClick` clears the right-hand selection after the
refill. Remove after Auto does nothing until the player selects again. The left-hand selection
indexes the available lists, which Auto does not change, and Add refuses an entry already
selected, so it stays.

| layer | handling |
|---|---|
| product tests | `CampaignTransferAutoTests.RemoveAfterAutoLeavesTheRefilledSelection` selects items 0 and 1, selects item 1 on the right, refills with points for item 0 alone, and Remove keeps item 0 |
| oracle, scenarios, frames | unaffected. The drivers and the headless host call `AutoSelect` on the transfer settings and never press the dialog's buttons |
| persistence | unaffected. The dialog selection is not stored |

## 21. A unit answers invalid for a field with no terrain (issue 501)

**Original.** `TAbstractUnit.ValidTerrain` (`Unit.PAS` 993 to 1003) reads
`MovePointTables[mask][TerrainType, OverlayType]` with no range check. A field with no terrain
stores -1, and the read then takes the byte one row before the selected movement table. The
movement init fills every table with -1 and writes a cost only where a template has one, and the
last terrain row of every template is -1. For every non-empty move set the byte is therefore the
last row of the table before it, -1, and the unit is invalid. For the empty move set the byte lies
before the table array, in unrelated memory, and its answer depends on that memory. The callers that
this change reaches are the army gate of a terrain change (`Army.PAS` 3065) and the army's terrain
notice (`Army.PAS` 730). A crushed hero drops its items, and `TItem.PlaceOnMap` compares the stored
terrain number with the border number (`Army.PAS` 4479), so -1 passes and the field takes the items.

**Port.** `Troop.ValidTerrain` answers invalid for terrain -1 before the table read, for every move
set. A non-empty move set gets the original's answer. The empty move set gets the same answer in
place of the read of unrelated memory. The clear-terrain brush over an army with a walking unit
fails the army gate and keeps the field's terrain. A removal that leaves no terrain under an
activated army marks its units, as the original does for a non-empty move set. The game
crushes them (`Army.PAS` 737 to 781), and the editor keeps them. `Item.PlaceOnMap` compares the
stored terrain number with the border number as the original does, so the items of a crushed hero
land on the empty field.

| layer | handling |
|---|---|
| product tests | `EmptyTerrainNoticeTests.TheClearTerrainBrushWithALandUnitOnTheFieldKeepsTheFieldAndTheUnit` runs the brush with -1 over an army with one walking unit, and the brush keeps grass and the unit. `ARemovalNoticeInTheEditorWithALandUnitOnTheFieldKeepsTheUnit` removes the terrain object under the same army in the editor, the notice carries -1, and the unit stays at its hit points because the editor skips the crush. `FiveSiteTroopDisposalTests.ATerrainLossInPlayCrushesTheWalkingUnitOfTheArmy` re-reads a grass field with no terrain sprite under a play army, and the unit is killed and retired with one crushed event at icon 2. `ATerrainLossInPlayDropsTheItemOfACrushedHeroOnTheField` crushes a hero with an item, and an item sprite on the field holds the item |
| oracle, scenarios, frames | unaffected. No compared run clears the terrain of a field that holds an army |
| persistence | unaffected. The change adds no stored state |

## 22. A panel draw marks children with the owner offset once (issue 532)

**Original.** `TAOWPanel.Draw` adds `FAOWWindow.FWinLeft` and `FWinTop` before it draws children (`AoWPanel.pas` 429 to 431). While that temporary position is in force, the hit test at line 478 calls `InvalidateRect` with the child's draw rectangle. `InvalidateRect` adds `FAOWOwner.FWinLeft` and `FWinTop` again (lines 107 to 109) and tests children against that sum (lines 114 to 118). A child of a panel whose window is not at the screen origin is tested one owner left too far right and one owner top too far down. The later call (lines 486 to 492) restores the stored position first and builds an absolute rectangle, so that call adds the owner once.

**Port.** `Panel.InvalidateRectangle` reads `AbsoluteLeft` and `AbsoluteTop` once and does not change `WinLeft` or `WinTop` (`Panel.cs`). `Panel.Draw` blits with the same absolute origin. Both calls add the owner once. The port does not put the double add back.

| layer | handling |
|---|---|
| product tests | `PanelCoordinatesTests.APanelInvalidateMarksTheChildAtTheSingleAbsoluteOrigin` invalidates a rectangle in a panel whose window is not at the origin. The child under the single-add rectangle is marked for redraw, the child the double add would test there stays drawn, and the panel's stored position stays. `PanelCoordinatesStayFixedAcrossInputWheelAndDrawWhileChildrenSeeAbsoluteOrigin` checks that the child clip in `Panel.Draw` is the single absolute origin |
| oracle, scenarios, frames | unaffected. The choice of which sibling is marked dirty changes no stored state. The frame and oracle comparisons already run against the port after this refactor, and this fix does not move those results |
| persistence | unaffected. A panel position is layout, not a stored field |

## 23. A handler write to a panel position during dispatch is kept (issue 532)

**Original.** `CheckMouseDown`, `CheckMouseUp`, `CheckMouseMove` and `Draw` add the owner position, call the children, then write `FOrgLeft` and `FOrgTop` back (`AoWPanel.pas` 513 to 554, 558 to 597, 600 to 640, and 502 to 503). A child handler that assigns the panel's `WinLeft` or `WinTop` assigns the temporary field, and the restore discards it. The panel's own mouse handler runs after the restore, so a write there is kept. `Setup` and `Update` add the owner only when the owner is itself a panel (lines 314 to 318 and 342 to 346).

**Port.** The panel keeps its stored `WinLeft` and `WinTop` through dispatch. A handler that assigns them assigns the stored position, and the assignment remains. The census of issue 532 found no handler that assigns a panel position from inside that child call. `MultiWinUpdate` assigns `GamePanel.WinTop` and `BottomPanel.WinTop` from the multi window's own update (`AOWMultiWin.pas` 112 to 119), outside the temporary add, and both sides keep that write.

| layer | handling |
|---|---|
| product tests | `PanelCoordinatesTests.AChildHandlerWriteToThePanelPositionDuringDispatchIsKept` moves the panel from a child mouse handler during dispatch, and the new position stays after the call. `PanelCoordinatesStayFixedAcrossInputWheelAndDrawWhileChildrenSeeAbsoluteOrigin` reads the panel position from child mouse and draw handlers, and it stays the stored position |
| oracle, scenarios, frames | unaffected. No handler assigns a panel position during the child call, so the kept write has no compared input |
| persistence | unaffected. The dialog layout is not stored |

## 24. A queued event log callback receives its own log (issue 520)

**Original.** `TAoWHSMap.ClearExecuteEventLogBuffer` (`AoWHSMap.PAS` 1926 to 1935) calls `Done(GetItem(1)^.Log)` for record 0. `GetItem` reads `FList.List[Index]` with no count test (`EventLog.pas` 300 to 303). `TList.Delete` moves the tail down and leaves the old last slot. A queue of two logs calls the first callback with the second log, then the second callback with its own log. A queue that never held two items reads an unset slot.

**Port.** `ClearExecuteEventLogBuffer` calls each callback with that callback's own log, then deletes the record. A typed callback casts the log it was registered for, and the cast holds.

| layer | handling |
|---|---|
| product tests | `UncheckedBoundTests` queues one log, two logs of one class, and two logs of different classes. Each callback receives its own log and the queue is empty. On main the one-item queue and the second round of two logs throw `IndexOutOfRangeException`, and the two classes throw `InvalidCastException` |
| oracle, scenarios, frames | `check-n8ntt3t8` compared 14 of 14 token traces and 239 of 239 saves. Scenarios kept 92 of 92 states and 92 frames. Frames kept 102 of 102. No trace moved |
| persistence | unaffected. The queue is not stored |

## 25. An area-spell overlay and a flood skip a hex off the level (issue 518)

**Original.** `TGlobalTargetSpell.ShowTargetSelection` (`GlobalTargetSpells.pas` 452 to 455) accepts `X <= Width` and `Y <= Height` and then reads `Level.Field[X, Y]`. `Y = Height`, and the last column of the last row, are past the field array. `X = Width` on an earlier row is the first field of the next row. `TFloodControl.Flood` (`GlobalEnchantmentSpells.pas` 1098 to 1158) walks the neighbours of a water field with no bounds test. From the last row that walk reads `Y = Height`.

**Port.** `ShowTargetSelection` reads a field only when `X` and `Y` are inside the level. `Flood` skips a neighbour that is off the level. A bordered map keeps border on the last row, so a shipped flood does not start there. An unbordered last-row water field no longer reads past the array. The neighbours that are on the level are unchanged.

| layer | handling |
|---|---|
| product tests | `UncheckedBoundTests` calls `HealingShowers.ShowTargetSelection` for every hex number within radius 2 of the last playable row that the inclusive test accepts and that is past the field array. A second test sends the hex numbers at `X = Width` on rows above the last, and a field read there fails the test. `Flood` runs on a level whose last row holds water next to one grass field, with border everywhere else. The grass field gets the one flood record and no border field gets one |
| oracle, scenarios, frames | `check-n8ntt3t8` compared 14 of 14 token traces and 239 of 239 saves. Scenarios kept 92 of 92 states and 92 frames. Frames kept 102 of 102. No trace moved |
| persistence | unaffected |

## 26. Terrain number -1 is impassable at the global move table (issue 518)

**Original.** `TMovePointTable` is `array[0..15, -1..14] of Shortint` (`intf_P1_01.inc` 470). The tables are contiguous. Terrain -1 of a mask above 0 is terrain 15 of the previous mask, at the same overlay. `P2InitializeMovePoints` fills every table with -1. For each entry it then writes the least template cost among the set move bits that is not -1, and it writes nothing when no such cost exists. Terrain 15 of every movement template is -1, so terrain 15 of every filled mask stays -1. `ValidTerrain` and `ExecuteStormDamage` index the global array (`Unit.PAS` 1000 and 1175). `MovePointCost` copies one table onto a local and indexes the local (`Unit.PAS` 1198 to 1203). Terrain -1 of that local is the stack in front of it, not the previous mask. `TArmy.MoveOnMovePoints` does the same with its own local (`Army.PAS` 1450 to 1466). Mask 0 has no previous table. The bytes in front of the global array are not derived.

**Port.** The rule for terrain -1 at the global array lives in two places. `Troop.ValidTerrain` answers terrain -1 through the early return of section 21, for every move set, before it indexes the table. `MovementTables.Cost` returns -1 for terrain -1 when the mask is above 0, and otherwise indexes the table. `Cost` has one caller, `ExecuteStormDamage`. There a unit that keeps a move type after the flying bit is cleared gets the previous mask's border row, impassable, and single damage. A unit whose only move type is flying reaches mask 0, and `Cost` still indexes and throws `IndexOutOfRangeException`. That case is an accepted residual. The original reads the bytes in front of the global array there, and those bytes are not derived. Issue 505, in work elsewhere, lists the sites that read terrain -1 on a field with no terrain and stops on them. `MovePointCost` and `MoveOnMovePoints` still index their local copy. The terrain read that produces -1 is unchanged.

| layer | handling |
|---|---|
| product tests | `UncheckedBoundTests` pins terrain 15 of every mask at -1. A flying and walking unit on a field with no terrain takes single storm damage through `Cost`, where main throws `IndexOutOfRangeException`. A walking unit on a field with no terrain gets `CanPlace` false and no throw. `ValidTerrain_NoMoveTypesAndTerrainMinusOne_ReturnsFalse` answers false for a unit with no move types. `MovePointCost` still throws on terrain -1 |
| oracle, scenarios, frames | The census run `check-uemteb2u` counted terrain -1 at this lookup as 0 across 207 host processes. `check-n8ntt3t8` compared 14 of 14 token traces and 239 of 239 saves. Scenarios kept 92 of 92 states and 92 frames. Frames kept 102 of 102. No trace moved |
| persistence | unaffected. The tables are computed, not stored |

## 27. A throwing AI action is dropped and the turn still ends (issue 516)

**Original.** `TAIExecuter.Process` catches every exception and shows `AI ERROR` (`AI.pas` 1006 to 1008). After the `except` it runs `SynchroniseEnd` and clears `aesExecuting`. The active action stays in place. The next cycle runs it again. A throw that repeats never reaches `EndTurnAIPlayerAction`, and the player's turn does not end.

**Port.** One cycle splits into action code and executor code. Action code is every call from the cycle into an action: `Activate`, `Process`, `Deactivate` and `Dispose` in the Main phase and the Loop phase, and `Process` and `Dispose` of the fallback end turn action below. `AIPlayerControl` catches a throw from each of these calls, and the throw counts as a false return of that call. The current action is cleared in a `finally` wherever an action leaves the control, so a throw never leaves a stale current action.

Everything else in the cycle is executor code, and a throw there propagates. That covers the headless hooks, `IsBusy`, `TokenManager.PlayerReady`, `MoveExecutor.Process` outside its own catches, `SetupProcessPhase` with the action calls inside it (`CreateInstance`, `Setup`, and the `Dispose` of an action that `Setup` refuses), and the executor bookkeeping. Two bookkeeping throws are real. In the simultaneous loop, `Players[Player].AIControl` raises a null reference when the cycle deactivated the last AI player and the player's `Process` still returned true, because `DeactivatePlayer` then sets `Player` to null. `TokenCyclesCaptured` asserts that the executor still holds the token lock, and an action of that cycle that calls the public `TokenCyclesCaptured` itself makes the executor's own call raise the assertion failure. The executor makes that call only when the cycle drove every player or reached its token cycle count. A cycle that ends on process time makes no second call, and the next capture passes its own assertion. The player-list read after the last driven player does not throw. It wraps to the first driven player. Under the switch it returns player 0, as `TByteList.Get` does (section 30). A propagating throw does not end the turn. `AIExecutor.Process` still runs `SynchronizeEnd` and clears `Executing` in a `finally`, as the original does after its `except`, so the map's synchronize count and the token recorder's origin stay in step. A throw that propagates out of the simultaneous branch skips that cycle's `TokenCyclesCaptured`, so `TokenLocked` and the token executor lock stay held after the frame. The original's `except` skips the same call. The next cycle enters the branch on the held lock and can release it.

A throw in a Main-phase action is a false return. The action is deactivated and disposed on the path `Process` uses when an action returns false (`AI.pas` 505 to 511). Later actions of that phase still run. AutoProduce still runs. EndTurn still runs. The turn ends through `EndTurnAIPlayerAction` when that action runs. A throw in `Activate` drops the action the same way, and a throw in `Deactivate` or `Dispose` still takes the action out of the list. The direct end-turn fallback runs only after a throw in one of these calls, and only when the dropped action was the EndTurn action, or when the action list is empty after the drop. The fallback queues one `EndTurnTokenEvent` the way `EndTurnAIPlayerAction.Process` does. Outside a single process cycle that queues the event. Inside a single process cycle it queues nothing.

A throw in a Loop-phase action is deactivated and left in the list, the path a false return takes (`AI.pas` 538). A throw in its `Activate` leaves it inactive and in the list, and a throw in its `Deactivate` leaves it in the list with no current action. Later loop actions of that cycle still run. The same instance runs again on a later cycle.

The first throw of an action instance shows `AI ERROR` and writes an error log entry. The entry names the player and the location, and it carries the exception object. A later throw of that same instance logs at debug level and shows no dialog. Turn mode builds a new action list at the player's next activation, so the next turn has a new instance and reports again. Simultaneous mode keeps the instances until the day ends. A Loop-phase action that throws on every frame of that day reports once, and the later frames log at debug level and show no dialog. A fault while the report is built or while the dialog shows is caught and logged at error level with both exceptions, and the cycle goes on. The instance counts as reported once the report is attempted.

In Turn mode the later Main-phase actions run in the same activation, and the disposed action does not run again. In simultaneous mode the same drop applies. The other players keep their day, and the dropped Main-phase action does not run on later frames.

The level-0 read in `ValidUpgradeCity` returns false and does not throw. This rule covers any later throw, including the production-level write above 4 that still uses the direct index.

| layer | handling |
|---|---|
| product tests | `AIUncheckedIndexTests`. `AThrowingActionLogsTheExceptionAndEndsTheTurn` pins a Main-phase throw: the action leaves the list, a later action still runs, the turn ends through EndTurn, one error entry carries the exception and one dialog is shown. `AThrowingEndTurnActionAloneEndsTheTurnThroughTheFallback` and `AThrowingActionAloneEndsTheTurnThroughTheFallback` each read one end turn token from the fallback. `ALoopActionThrowLogsOnceAndStaysInTheList` is the pin of the once-per-instance report: the same instance throws on two cycles, stays in the list, and logs one error and one debug entry with one dialog. `ALaterLoopActionRunsAfterAThrowingOne` runs the next Loop action in the same cycle. `AnActionWhoseActivateThrowsIsDroppedAndTheCycleCleansUp` and `AnActionWhoseDeactivateThrowsIsDroppedAndTheCycleCleansUp` drop the action, run the later actions, end the turn, and read `Executing` clear and the synchronize count back. `AFaultingDialogStaysInTheCycle` logs the dialog fault with both exceptions and ends the turn. `AMainActionWhoseDisposeThrowsAloneEndsTheTurnThroughTheFallback` takes an action out of the list after its `Dispose` throws and reads the fallback token. `ALoopActionWhoseActivateThrowsStaysAndALaterActionRuns` and `ALoopActionWhoseDeactivateThrowsStaysAndALaterActionRuns` keep the throwing Loop action in the list and run the next one |
| oracle, scenarios, frames | unaffected. The compared starts do not throw from an AI action |
| persistence | unaffected. The catches write no save field |

## 29. A throwing combat token ends instead of retrying (issue 534)

**Original.** The ranged token `TCAbRangedTE.Execute` starts at `Result := erRetry`
(`CombatTE.pas` 943). The three move tokens start at `Result := msMoving`
(`TCombatMoveTE.DefaultMove` line 338, `TCMeleeMoveTE.LastMove` line 460,
`TCAbTouchMoveTE.LastMove` line 640). The move executor maps `msMoving` to a retry. The states
from line 351 to 1369 catch every exception, call `MessageBox` with "Error during Token ...",
and leave that starting result in place. The executor keeps the event and runs it again. A
throw before the state increment repeats the same state, and each pass opens the dialog again.

**Port.** Each of the four tokens has one failure end. Every failing path takes it, the inner
catches and the outer catch alike, and that end runs exactly once. An arithmetic overflow
keeps the pass C warning and the caller retries, and that path skips the failure end. The
failure end logs the original exception at error, shows the original dialog once for that
call, and sets `Done`. The three move tokens set `MoveStatus.Done`, and the move executor
maps that to `ExecuteResult.Done`. The caption and the dialog text are built inside the
failure end, so a throw while formatting them leaves the original exception on the error log.
A later catch in the same call logs at debug and shows no second dialog.

The failure end runs the same cleanup the normal `Done` end runs, through one shared local
function. The result is set to `Done` before the log, the dialog and the cleanup, so a throw
in the failure end still ends the token. Each cleanup step runs on its own. A throw in one
step is logged at debug and the later steps still run. A failed token spends the unit's
activation in all four files before that cleanup. Move points go to 0, as a strike that
finished does. The combat move failure end also cancels the sprite move, so `Moving()` is
false afterwards.

Issue 559 splits the enabled read from the cleanup. The selection step reads `GetEnabled` apart from the writes that follow it. When the read
answers, the failure end keeps the original normal-end gate. Melee (`CombatTE.pas` 563 to 572)
sets move points to 0, unselects, and stores the last hex when the unit is the current combat
player. A disabled unit skips that block. The original melee gate does not clear the selected
ability or the selected spell. Touch (902 to 913) sets the action to move, clears the selected
ability, sets move points to 0, unselects, and stores the last hex for the current combat
player. A disabled unit skips that block. The original touch gate does not clear the selected
spell. Ranged (1356 to 1366) frees the sound outside the gate. An enabled unit clears both
selection fields, unselects, and stores the last hex for the current combat player. A disabled
unit or a nil unit skips that block. The original ranged gate does not zero move points. Combat
move (442 to 447) stores the last hex only when the unit is enabled and is the current combat
player. A disabled unit, and an enabled unit of another player, skip the store. The original
combat-move gate does not unselect and does not clear the two selection fields. The port spends
the activation in a separate step in all four files.

A throw from `GetEnabled` on the normal end leaves. A throw from `GetEnabled` on the failure
end clears both selection fields, stores the last hex when this unit is the current combat
player, and then unselects. The store runs before `Unselect`. A throw from the store, including
an empty player list, leaves `Unselect` uncalled. A throw from `Unselect` leaves the last hex
already stored and both selection fields already clear, and that `Unselect` exception is the
one `RunStep` logs. The caller then skips the original gate. A null unit skips the step. The
throw path writes the two selection clears even where the original gate does not.

Assigning the hex sprite map does not clear the per-game failure log. A game load
(`LoadHsm` after activation, and `InstallReadMap`) and a new map (`NewHsm`) call
`NoteInstalledGame`, and that call clears the log. The next failure of a site logs at error
again. `NewHsm` has no caller in the product. It still counts as a game start. A detached
read restores the installed map and leaves the log in place. The file dialog's campaign
preview is one such read. Production code does not install a map through the `GameEngine`
`HexSpriteMap` setter. That setter is `internal` and forwards to `SetHexSpriteMap`.
`SetHexSpriteMap` stays public and does not clear the failure log. Tests assign a map through
the internal setter without clearing the log.

The failure end takes back what the token created in this call and has not executed. Each effect
that the state 1 walk of this call touched loses its `CombatAction`, so no later command runs it.
Effects the ranged token created in this call that have not run are removed. A state 1
failure leaves effects from earlier calls to finish their flight. Damage and mana that already
applied stay applied.
A ranged state 1 throw in the middle of the walk keeps the strikes already applied and loses
the rest. A touch round attack keeps a neighbour strike that already applied. A combat move
free strike keeps the visuals already shown, and damage that `EndStrike` left unapplied is lost.

Two residuals stay. A touch possess that succeeds and then throws on a bad graphics index
leaves the possessed unit's sprite on the hex. A step that ends after `StepUp`, when
`StepBack` never runs, leaves the step offset on the sprite, and the logical hex stays
right. The emulation switch stays off. The endless dialog is the bug this change fixes.

| layer | handling |
|---|---|
| product tests | `TokenEventFailureTests.ASpellPastTheTableLeavesTheQueueAfterOneDialog` builds a ranged token with spell id 10000, runs the executor at most four times, and reads an empty queue, one dialog "Error during Token Start", one error log 35521 whose exception is `IndexOutOfRangeException`, move points 0, and an empty effect list. `AMeleeOuterCatchSpendsTheActivation` throws from `ExecuteStrike` through the outer catch and reads move points 0 and an empty melee round. `ACombatMoveThrowMidStepClearsMoving` throws on the second step and reads `Moving()` false and move points 0. `ACleanupThrowLogsOnceAndSpendsTheActivation` throws again inside the cleanup and reads one dialog, one error 35521, one debug 35522, and move points 0. `ARepeatedDialogSiteLogsTheFirstErrorAndTheRepeatAtDebug` enters one dialog site twice and reads error 35521 then debug 35522. `AnExecutedMeleeStrikeStaysInTheLogbookWhenALaterCallThrows` and `AnExecutedMeleeStrikeStaysInTheLogbookWhenUnselectThrows` read the logged strike in the logbook. `ATouchFailureAfterTheActionIsCreatedEndsTheMove` reads one dialog and move points 0. `TwoFailedTokensEachLogAtError` records at debug and reads two error logs 35521 and zero debug logs 35522. `AGameLoadLogsTheFirstFailureOfASiteAtErrorAgain` reads error, debug, debug after the map is assigned, then error after a game load. `ARunningGameKeepsTheSiteGuardAcrossADetachedRead` reads error, debug, then debug after a detached read restores the running map. `AMeleeGetEnabledThrowClearsTheSelection`, `ATouchGetEnabledThrowClearsTheSelection`, `ARangedGetEnabledThrowClearsTheSelection` and `ACombatMoveGetEnabledThrowClearsTheSelection` each throw from `GetEnabled` on the failure end and read both selection fields at -1, the last hex stored, and one debug 35522 whose exception is `InvalidOperationException`. `BattleAIOverflowShapeTests.RangedExecuteOverflowWritesTheWarningAndANullUnitReachesTheDialog` reads `Done` for the null unit, an error log for that dialog, and `Retry` for the overflow |
| oracle, scenarios, frames | unaffected. A compared run does not throw inside a combat token. A throw in the original repeats the dialog, so a compared run that threw does not finish |
| persistence | unaffected. The change adds no stored state. The live queue drops an event only when that event throws |

## 30. The AI executor wraps its driven player list (issue 510)

**Original.** `TAIExecuter.Process` steps to the next driven player in simultaneous mode and wraps with `if Index > FPlayers.Count then Index := 0` (`AI.pas` 997 to 999). After the last driven player the index equals the count. The test does not wrap. `TByteList.Get` returns the default 0, so player 0 takes the next cycle when that player is not in the list. The next step finds `IndexOf(0)` equal to -1 and returns to index 0. The read does not throw.

**Port.** The same step wraps when the index has passed the last driven player, and the next cycle runs the first player in the list. An empty list keeps the player `DeactivatePlayer` already cleared. A player that removes itself during its cycle is absent from the driven list, and the next step starts again at the first driven player. The original does the same, and both switch states keep that step. Under the switch the index that equals the count stays unwrapped and the read returns player 0.

The loop runs only in simultaneous mode, and only while the driven list is not empty at the start of the cycle. Turn mode does not enter it. The two rules pick different players when the list is not empty and its first entry is not 0. A new day activates the non-human players from index 0 upward. Player 0 is the independent player and is playing, so the list starts at 0 and both rules pick player 0. The rules differ once the independent player is not the first driven player.

The oracle scenario starts are turn-mode games. The campaign starts `campaign_transfer`, `campaign_victory` and `campaign_heroes` store Turn on the map and on the campaign. A campaign that already has a completed scenario keeps that stored mode. None of these starts enter the simultaneous loop.

| layer | handling |
|---|---|
| product tests | `AIUncheckedIndexTests.TheSimultaneousLoopWrapsToTheFirstDrivenPlayer` drives players 1 and 2, both busy, so the second advance is the step after the last driven player. With the switch off the next player is 1. With the switch on the next player is 0, and 0 is not in the driven list. `Issue510PathTests` adds one driven player, the cycle after that player 0 read, a player removed during the cycle, a player added during the cycle, an emptied list, and a player that removes itself. Each row runs with the switch off and on |
| oracle, scenarios, frames | unaffected. The compared starts are turn mode, so the simultaneous loop does not run |
| persistence | unaffected. The change adds no stored field |

## 31. An empty local human list does not seat the independent player (issue 510)

**Original.** The turn start and the simultaneous start read `LocalHumanPlayers[0]` with no range test (`PlayerC.PAS` 773, 813, 1376, 1610, 1641 and 1642). `TByteList.Get` on an empty list returns 0. The game seats the independent player. The simultaneous new-map path then asserts that the seated player is not independent (`PlayerC.PAS` 1584). The password check on a simultaneous loaded map reads the same slot twice (1641 and 1642). The setup screen refuses a game with no human (`AoWSetup.pas`, `GetPlayerSetupValid`). A loaded map with no human, and a campaign scenario whose only human was turned into a CPU, still take the read. The token log reads the same slot for the local player line and the race line (`AoWHSMap.PAS` 1458 and 1460) when token logging is on.

**Port.** An empty list leaves the seated player as it stands, and the simultaneous assert does not run. The password check does not read the independent player's settings. The token log omits the local player line and the race line. Under the switch the empty read still seats player 0, the assert still runs, and the password check still reads player 0. The token log names player 0 on the local player line, and the race line faults into the catch, as it did before this change.

A hot-seat start has more than one local human, so activation forces turn mode and the turn start sets the combat-request flag. That branch seats nobody from this read. A played play-by-email start has human players and is email, so it takes the same branch. Driving human seats from the headless host keeps the human type, so the list stays non-empty. The compared runs that do take the read are the all-CPU turn starts. Every prepared oracle scenario is one. `campaign_transfer` turns the only human seat into a CPU after setup and then starts the next scenario in the campaign's stored Turn mode, so that start takes the read too.

| layer | handling |
|---|---|
| product tests | `EmptyLocalHumanTests`. `AnEmptyLocalHumanListLeavesTheSeat` leaves player 1 seated in turn mode and in simultaneous mode when the switch is off, and seats the independent player when the switch is on. `ALocalHumanIsSeated` seats the one local human in both modes, and the simultaneous assert passes. `TheSimultaneousAssertRunsOnlyForASeatedLocalHuman` leaves an empty list seated on the independent player. The assert throws under the switch and does not throw with the switch off. `Issue510PathTests` drives the same seat through an all-CPU single-computer map start, the simultaneous password check and the token log, in both switch states |
| oracle, scenarios, frames | emulated. The comparing hosts set the switch, so an all-CPU turn start still seats player 0. The game and the playtests run without the switch and leave the seat |
| persistence | emulated. The seated player is a runtime field set in the `GameMap` constructor to player 1 (`GameMap.cs` 62) and in the original constructor to 1 (`AoWHSMap.PAS` 379). It is not saved. Compared runs re-derive it at each load, and under the switch the derived seat is player 0 |

## 33. AI research checks research prices and mana returns use mana weights (issue 517)

**Original.** `TAutoProduceAIPA.ExecuteResearch` checks the production gold and mana prices before
starting research, then charges the research prices (`AI.pas:1278-1284`). A research whose production
price exceeds the pool is refused even when its research price fits. `TAIBudgetManager.ReturnFromBudgets`
weights each budget's mana return by its reserved gold and divides by total reserved mana
(`AI.pas:1906-1911`). A budget with mana but no gold can retain its mana while gold in another budget
drives the distribution.

**Port.** `AutoProduceAIPlayerAction.ExecuteResearch` checks and charges the research prices.
`AIBudgetManager.ReturnFromBudgets` weights the mana return by reserved mana. Under the gate's emulation
switch (`AOW_EMULATE_ORIGINAL_BUGS=1`, `GateSwitches.EmulateOriginalBugs`) both original rules remain.

| layer | handling |
|---|---|
| product tests | `OriginalAIBugTests.ResearchAffordabilityUsesResearchPrices` refuses the original's production-price check and accepts the research-price check under the two switch states. `ManaReturnsAreWeightedByReservedMana` pins a mana-only budget beside a gold-only budget under both states |
| oracle, scenarios, frames | emulated. Transporter research and reservation validation are live AI paths whose expenses affect later choices and the random stream |
| persistence | unaffected. The change adds no stored state |

## 34. Transport continuation uses the next gap and a discarded move fails its units (issue 517)

**Original.** After the fast transport-path search succeeds, `TAIMoveControl.ProcessTransporterCanMove`
sets the next destination to `FTransportSource`, repeating the first gap. The exact-path branch uses
`FTransportDestination` (`AIGroup.pas:4092-4097` and 4115 to 4119).
`TAIMoveControlSettings.Clear` clears Y of `FTransportDestination` while the other transport locations
clear X (`AIGroup.pas:3860-3864`). `TAIMoveExecuter.ProcessExecuteMoves` skips the unit-status update
when `RetrieveArmy` finds no source army, then discards the move in both the single-move and
simultaneous-move branches (`AIGroup.pas:6198-6227`). Its units stay Queued.

**Port.** The fast continuation selects `TransportDestination`, and reset clears its X. A missing source
army marks the queued unit entries Failed. The single-move branch also sets the executor status to
Failed, matching a move-start failure. Under the gate's emulation switch the first source is repeated,
reset clears Y, and discarded entries stay Queued.

| layer | handling |
|---|---|
| product tests | `OriginalAIBugTests.TheNextTransportGapUsesItsOwnDestination` drives `ProcessTransporterCanMove` and reads the next path destination under both switch states. `MoveSettingsClearTheTransportDestinationX` pins reset under both states. `AMissingSourceArmyFailsItsQueuedUnits` covers one move and a simultaneous pair under both states |
| oracle, scenarios, frames | emulated. Transport path costs, stale move settings and discarded queued moves can change later AI state |
| persistence | unaffected. These move controls are runtime state and add no stored state |

## 35. Production priority, upkeep and candidate draw count their own values (issue 517)

**Original.** `TAIGroupProductionControl.UnitProductionPriority` exits with its initial -1 when a unit
covers a needed damage type (`AIGroup.pas:2494-2499`). `AddProduction` first adds the production's gold
and mana prices to their totals, then assigns upkeep as that total price plus the new upkeep
(`AIGroup.pas:2586-2590`). `Process` passes the last eligible zero-based candidate index to `Random`,
excluding the last candidate (`AIGroup.pas:2791-2798`).

**Port.** A per-type match continues to the roster priority. Upkeep accumulates only upkeep. The random
draw receives the eligible candidate count, the last index plus one. Under the gate's emulation switch
the original early return, price-based upkeep and excluded last candidate remain.

| layer | handling |
|---|---|
| product tests | `OriginalAIBugTests.AUsefulPerTypeProductionCandidateGetsItsPriority` pins a Fire-strength candidate under both switch states. `ProductionUpkeepAccumulatesOnlyUpkeep` adds two productions and pins both upkeep totals under both states. `ProductionRandomDrawIncludesTheLastCandidate` drives the production `Process` loop with three candidates and a seed that selects the last eligible candidate under the fix and the middle candidate under emulation |
| oracle, scenarios, frames | emulated. Candidate priority, upkeep reservations and the random draw change production and later game state |
| persistence | unaffected. The change adds no stored state |

## 36. Cooperation includes the first group and compares both advantages (issue 517)

**Original.** `TAIGroupCooperationControl.GetCooperateMoveDays` starts its loop at slot 1 and skips the
first group (`AIGroup.pas:2856-2864`). `ValidCooperationGroup` compares `Advantage1` with itself and
therefore always selects `Advantage2` (`AIGroup.pas:2981-2984`).

**Port.** Move days include every cooperating group. The validity test takes the greater of the two
advantages. Under the gate's emulation switch the first group is skipped and the second advantage is
selected.

| layer | handling |
|---|---|
| product tests | `OriginalAIBugTests.CooperationMoveDaysIncludeTheFirstGroup` pins one group's move days under both switch states. `CooperationUsesTheStrongerAdvantage` drives `ValidCooperationGroup` with each advantage greater in turn under both states |
| oracle, scenarios, frames | emulated. Cooperation time and acceptance change target priority, group membership and later state |
| persistence | unaffected. The change adds no stored state |

## 37. Per-type strength requirements reach all three AI controls (issue 517)

**Original.** Recruitment, production and cooperation each copy only their scalar strength request to
the remaining scalar on activation (`AIGroup.pas:2268-2274`, 2654 to 2660 and 2932 to 2938). Their
per-type remaining arrays never receive the requested values. Recruitment reset clears its scalar a
second time instead of the requested array (`AIGroup.pas:2254-2255`). Production and cooperation clear
the requested array, but all three leave the remaining array untouched across reset.

**Port.** Each reset clears the requested and remaining arrays. Each activation copies the requested
array to the remaining array. This covers recruitment, production and cooperation, the complete sibling
family. Under the gate's emulation switch the original reset and activation state remains.

| layer | handling |
|---|---|
| product tests | `OriginalAIBugTests.PerTypeRecruitmentRequirementsResetAndReachActivation`, `PerTypeProductionRequirementsReachActivation` and `PerTypeCooperationRequirementsReachActivation` pin reset carryover, activation and completion under both switch states |
| oracle, scenarios, frames | emulated. Per-type requirements change recruitment, production, cooperation and target readiness |
| persistence | unaffected. These controls are runtime state and add no stored state |

## 38. Zero-move groups no longer fault target evaluation (issue 517)

**Original.** `TAIGroupTargetSelector.ValidateTargetOverlap` divides by the other group's and the
current group's `GetMovesMin` without a zero guard (`AIGroup.pas:3107-3117`).
`GetTargetSetupPriority` also divides by `GetMovesMin` without a guard (`AIGroup.pas:3195-3197`). A
group whose every unit has zero moves faults the original.

**Port.** Target setup reads the raw target move points. A positive distance at zero moves produces an
unreachable day count, and target priority returns `int.MinValue`. A non-positive distance produces zero.
Overlap reads the remaining distance after subtracting the current group's remaining move points. It uses
`days < otherDays`, equivalent to the original `days + 1 <= otherDays` without overflowing the unreachable
count. A zero-move other group does not block a target, and a zero-move current group does not claim a
distant overlapping target. Every later priority adjustment preserves the unreachable rank. No penalty or
bonus applies to it, so it sorts below every reachable target at every sort and is chosen only when no
reachable target is valid. Target sorting compares priorities without subtraction. Distance zero stays
reachable and takes the normal computation, including transport, existing-target and overlap adjustments.
For every nonzero move count, priority uses the original truncating division with no ceiling adjustment.
The emulation switch stays off because the original faults where the behavior differs.

| layer | handling |
|---|---|
| product tests | `OriginalAIBugTests.TargetPriorityWithZeroMovesIsUnreachableAtAPositiveDistance` covers the unreachable priority at positive distance and the normal priority at distance zero. `ZeroMoveTargetSetupSortsTheUnreachableTargetLast` drives activation with a reachable target beside an unreachable one. `ZeroMoveTargetProcessKeepsTheUnreachableRank` drives completed cooperation, complete recruitment and a production day penalty with and without a reachable target, and checks both the preserved rank and the selected target. `TargetPriorityTruncatesDaysWithoutRoundingThemUp` pins negative moves and points. `TargetOverlapTreatsAZeroMoveGroupAsUnreachable` covers a zero-move other group, a zero-move current group and the original result for non-positive current points |
| oracle, scenarios, frames | unaffected. The port differs only where the original faults on a zero-move group |
| persistence | unaffected. The change adds no stored state |

## 39. Target trimming keeps exactly the configured limit (issue 517)

**Original.** `TAIGroupTargetSelector.Activate` deletes targets down to index `FTargetLimit + 1`
(`AIGroup.pas:3257-3259`). Indices zero through `FTargetLimit` remain, so the list holds limit plus one
targets.

**Port.** `TrimTargetsToLimit` deletes from the last index down to the limit index, leaving exactly the
configured number. Under the gate's emulation switch it leaves limit plus one.

| layer | handling |
|---|---|
| product tests | `OriginalAIBugTests.TargetTrimmingKeepsExactlyTheLimit` drives target `Activate` with four targets and a limit of two under both switch states |
| oracle, scenarios, frames | emulated. The extra target can change later target selection |
| persistence | unaffected. The change adds no stored state |

## 40. Wander resume accepts a target in column zero (issue 517)

**Original.** `TAIGroupWanderControl.Process` resumes a mode-1 target only when its X is above zero
(`AGCPlugins.pas:358-364`). A reachable target in column zero is redrawn every turn.

**Port.** The resume test accepts X equal to zero. Under the gate's emulation switch column zero is
redrawn as in the original. `StrategicMap.CenterOnLeader` (`AoWHSMap.PAS` 3103) uses the same test,
so a leader in column zero centers the view (`OriginalBugs521Tests.ALeaderInColumnZeroCentersTheView`).

| layer | handling |
|---|---|
| product tests | `OriginalAIBugTests.WanderResumeAcceptsColumnZero` drives the wander `Process` state selection for columns zero and one under both switch states. `OriginalBugs521Tests.ALeaderInColumnZeroCentersTheView` pins the view for columns zero and one under both switch states |
| oracle, scenarios, frames | emulated. Redrawing a target consumes the random stream and changes independent-group movement |
| persistence | unaffected. The change adds no stored state |

## 41. A postmortem save and a fault border after an ignored input exception (issue 528)

**Original.** `TApplication.HandleException` catches an exception that leaves an event handler, shows a message, and the application keeps running. It writes no save for that exception and it draws no border.

**Port.** The playable SDL host catches at `SdlDisplayHost.PumpEvents`, one level above the combat token catch and the AI action catch. One drain writes one postmortem and shows one message. A second throwing event in that same drain logs at error, keeps the fault mark, and writes no second file and shows no second message. A throw inside the save, the message or the logger is logged and does not leave the handler. The file sits under the user directory in `Postmortem`, in the own save format. A host whose player can open the folders names the full path in the message. A host whose player cannot names it as Postmortem/ and the file name. The log line keeps the full path. It is never a player's save and never the autosave. A campaign postmortem writes the campaign and leaves the live campaign stream bytes, the stream position and the modified flag as they were, on success and on a throw. The map image is built in another stream. With no strategic map, the file gets the bytes already in the stream. A save of the map or the campaign through `SaveHsm` or `SaveCampaign` that then fails puts the modified flag back to the value it had before that save. A successful player save and a successful autosave still end with the flag clear. The synthetic move that `CustomDisplay.UpdateFrame` sends when the pointer leaves the surface goes through the same handler call. `InputMapper.Leave` clears the inside mark before the sink call, as `Motion` does. The frame step `MainForm.DisplayUpdateFrame` marks the fault before it shows its existing frame message when `NewFrame` throws, and it writes no postmortem. From the first ignored exception until the process ends, the host draws a 2-pixel flashing red border on the presenter, over the frame and outside the game surfaces. A later player save in that process logs one warning that the game state is not known to be valid. A nested library save inside that action does not log the warning again. A stored file name on the exit prompt and on the save dialog, when expansion refuses it, stays the unexpanded name, with no postmortem and no fault mark. A stored map or campaign name on the load dialog, when expansion refuses it, stays the unexpanded name. The compare reads it as a different file and the load goes on, with no postmortem and no fault mark. A PBEM exit that cannot save its stored name shows the same save warning as its dialog twin and does not exit. A direct exit save records whether the game exited inside the try, shows that warning in the catch, and invokes the exit callback once after the try. The exit completions take that callback into a local and clear the field before the invoke, so a throwing continuation leaves no callback set. The test hosts and the headless host leave the exception uncaught.

| layer | handling |
|---|---|
| product tests | `RefusedNameTests` checks the query failure values and the read and write exceptions on the layered service and on `PhysicalFileSystem`, and it names the platform. A write of a drive other than the virtual drive throws `UnauthorizedAccessException`. A refused link returns the failure value on Linux. `ExtractRelativePath` returns the destination for a refused name. An extended path to a real file is found on Windows. `FileDialogPreviewErrorTests` types `ab:c` and a foreign drive into the three save branches and keeps the dialog. A failed exit save shows the save warning, keeps the modified flag, and a second exit still prompts. A campaign postmortem leaves the live stream bytes and position, including a writer that throws and a campaign with no strategic map, and it leaves the modified flag set. A refused stored name stays in the exit prompt and in the save dialog. A refused stored map or campaign name on the load dialog compares as a different file and the load goes on. A failed PBEM exit shows the save warning and does not exit. A throwing exit continuation after a successful save runs once, shows no warning, and leaves the callback clear. A throwing leave notice keeps the pointer outside. A throwing frame message still marks the fault. `InputExceptionTests` raises from a click, checks the log, the postmortem file, the message and the next frame, including a save that throws, two queued throws in one drain, a synthetic leave, and a captured frame with no border before the fault. A read of the presented pixels finds no red edge before the fault and a red edge after it. `InputFaultHostTests` treats a refused command line as a missing file and marks a frame exception without a postmortem. A throwing mouse release clears the selection rectangle. `InputBookkeepingTests` keeps the pointer, the double-click mark and the press after a throwing handler. `InputDispatchFailFastTests.AHeadlessWheelLeavesAThrowingHandlerUncaught` and `InputExceptionTests.ATestHostLeavesAThrowingClickUncaught` pin the fail-fast hosts. `AtomicReplacementTests.ASaveAfterAnIgnoredExceptionLogsAWarning` reads the later-save warning and the quiet postmortem write. `APlayerSaveLogsTheLaterSaveWarningOnce` logs that warning once when a player save also writes a library |
| oracle, scenarios, frames | unaffected. The compared hosts stay fail-fast. A frame capture reads the back surface, and the border is drawn after that copy |
| persistence | The postmortem file is an extra own document in its own folder. It is not a stored field of a player save. A later save writes the same bytes and adds one log line. A campaign postmortem leaves the live campaign stream bytes, the stream position and the modified flag unchanged. A failed save of the map or the campaign through `SaveHsm` or `SaveCampaign` restores the modified flag. A successful player save still clears it |

## 42. The realm hero scroll moves all three hero columns (issue 538)

**Original.** `TRealmWin.HeroVSBChange` writes the place-name list's offset beside the health and
level offsets (`AoWRealm.pas` 841 to 847). The hero names stay while their values move, and the
place names move without their actions.

**Port.** `RealmWindow.HeroScrollBarChange` writes `HeroNameList.ListOffset` and leaves
`PlaceNameList.ListOffset` alone. This changes presentation only.

| layer | handling |
|---|---|
| product tests | `OriginalDialogBugTests.HeroScrollMovesTheThreeHeroColumnsAndLeavesThePlaceColumn` fills six single-hero armies and checks all four offsets |
| oracle, scenarios, frames, persistence | unaffected: no compared result reads a dialog list offset |

## 43. A list translation drops every carriage return beside a line feed (issue 526)

**Original.** `TTranslateTextStream.TranslateStrings` (`Army.PAS` 5614 to 5644) splits a translation on `<eol>` or a line feed. After it copies the line in front of a line feed it runs `if (Length(S) < LineFeed + 1) and (S[LineFeed + 1] = #13) then Inc(LineFeed)`. `Pos` never returns a line feed past `Length(S)`, so the comparison is true only when the line feed is the last character. A Delphi string is 1-based and null-terminated. With range checks off, `S[Length(S) + 1]` reads the terminating zero. That byte is not a carriage return, so the increment never runs. A carriage return before the line feed stays inside the copied line. A carriage return after the line feed is not consumed, because the comparison is false whenever another character follows and the `and` then skips the index.

**Port.** The stream splitter uses one rule. A line feed together with every carriage return directly before it and directly after it is one break. A lone carriage return that touches no line feed stays in the text. The `<eol>` branch is unchanged. The read stays inside the string. A form list is a separate lookup. Each line is its own entry, with the form and the component as the context, and the line count stays.

The German language-frames host loads `Release.mld` entry 313. That fixture sets registry `Language` to 2 and starts a new game, and `InitializeHexSpriteSet` loads `Release.hss`. Entry 313 in the German column holds four carriage-return line-feed pairs in the middle of the help text. No fixture opens the Help window. The map save does not hold those lines. No compared result reads the loaded text.

Italian entry 778 of `Release.mld` ends with a carriage return and a line feed. On main the indexer throws there. `TreeReader.ReadObject` goes on when the load has no error handler, so `LoadHss` returns. The line in front of that line feed is already in the list, with the carriage return still on it, and the visit stops on that item.

The installed dictionaries that reach the line-feed branch are `Release.mld` entry 313 (German and Spanish, carriage return in the middle), entry 763 (Spanish, carriage return in the middle) and entry 778 (Italian, carriage return at the end). `ResStr.mld` entry 239 in French is the single string `Caverne` followed by a carriage return and a line feed. Resource strings go through `TranslateString`, which does not split. No list translation in the English or French columns of the game dictionaries contains a line feed. `AoW.mld`, `Campaign.mld`, `CampMaps.mld`, `CustMaps.mld` and `AoWSetup.mld` have no carriage return or line feed in any column. `AoWEd.mld` entries 597 and 598 carry carriage-return line-feed pairs in the native memo text and empty translations. The game does not load that dictionary.

| layer | handling |
|---|---|
| product tests | `TranslateTextStreamTests` pins the stream break, including every carriage return directly beside a line feed, a lone carriage return, and an unchanged `<eol>` branch. `FormListLanguage780Tests` pins that a form list, a menu included, is looked up one line at a time and that a line feed or `<eol>` inside one translation stays in that line. `InstalledDictionaryLineFeedsDropTheAdjacentCarriageReturn` pins each installed column's line count and the absence of carriage returns. `ItalianGamePackLoadSplitsEntry778WithoutATrailingCarriageReturn` loads the installed scenario set in Italian, reads entry 778, and checks that a `TextControl` item after that entry is translated. `AFailedPackLoadRestoresTheHostGlobals` checks that a thrown load restores the globals the fixture changed |
| language-frames | unaffected. The German host loads entry 313 and no compared result reads those lines |
| frames, oracle, scenarios | unaffected. Those fixtures leave the language at English, and no English list translation contains a line feed |
| persistence | unaffected. The help lines are filled in at load and are not a field of the map save |

## 44. A field with no terrain is not a warp destination (issue 548)

**Original.** `TTornado.CalculateWarpLocation` reads `Cost[TerrainType, OverlayType]` one byte into the army move table (`GlobalTargetSpells.pas` 1823 to 1844). Terrain -1 with overlay -1 is byte offset -16, in front of that local table. `TWarpParty.CalculateWarpLocation` indexes the army table at the field terrain (`GlobalSpells.pas` 660). A blank field is also the row of a move point table in path finding (`MoveT.PAS` 299 and 1443) and in the combat and strategic callers that take a field's terrain as the row. The original reads memory in front of those tables. That byte is not derived.

**Port.** `Tornado.SpellTableCost` returns -1 when the terrain is below 0, and the warp walk does not add that field. An offset at or above 256 still returns 0. `WarpParty.CalculateWarpLocation` treats a terrain below 0 as impassable and does not add the field. `MovePointTable.CostOf` returns -1 for a terrain outside 0 to 15, including the byte value 255 that a store of -1 keeps, and reads the same entry as the indexer for a terrain of 0 to 15. The field-terrain reads of a move point table use it, so a blank field is impassable. A caller that adds a penalty keeps a negative cost and does not add to it.

| layer | handling |
|---|---|
| product tests | `BlankTerrainIndexTests.TornadoSpellTableCostRejectsABlankField` reads the spell cost of terrain -1 and overlay -1 and gets -1. On main that read throws `IndexOutOfRangeException` at `MovePointTable.AtOffset`. `TornadoWarpFindsNoLocationOnABlankMap` walks from an army whose first in-bounds hex has no terrain, and the location is none. `WarpPartyFindsNoLocationOnABlankMap` does the same for Warp Party. `MoveControlTreatsABlankFieldAsImpassable` reads the path cost of a blank field and gets -1. `CostOfRejectsByte255` returns -1 for terrain 255. `CostOfMatchesTheIndexer` reads the same entry as the indexer for every terrain 0 to 15 and every overlay. `TornadoKeepsAGrassFieldBesideBlankFields` and `WarpPartyKeepsAGrassFieldBesideBlankFields` still take a grass field that sits next to blank fields. `CombatFireOnABlankHexStaysImpassable` does not enter a blank hex that holds combat fire |
| oracle, scenarios, frames | unaffected. No shipped map has a blank field. A terrain of 0 to 15 keeps the indexed cost |
| persistence | unaffected. The tables are computed, not stored |

## 45. A field with no terrain is not a cave destination (issue 548)

**Original.** `TCave.MoveExclusive` reads the destination cost one byte into the move table (`Cave.pas` 257 to 269). `EnterMovePoints` calls `TArmy.MoveOnMovePoints` on the destination terrain (`Cave.pas` 292). `CanEnterSelection` calls `MovePointCost` and keeps a unit when that cost is within its points (`Cave.pas` 300 to 315). A destination with no terrain is terrain -1. Those reads take the bytes in front of a local table. A bridge exit indexes the far field the same way (`HxBridge.pas` 160). An idle entrance has no destination and the original dereferences it.

**Port.** A destination terrain below 0 is not a candidate. `MoveExclusive` does not call `ExecuteExternalMove`. `EnterMovePoints` returns -1. `CanEnterSelection` returns 0. A bridge exit skips a far field whose terrain is below 0. An idle entrance still dereferences the missing destination. A terrain of 0 to 15 keeps the one-byte cost read and the bridge's own cost.

| layer | handling |
|---|---|
| product tests | `BlankTerrainIndexTests.CaveMoveExclusiveSkipsABlankDestination` steps a cave whose other level is blank. The move control starts at (2, 2, 1) and stays there, so the external move does not run. `CaveEnterMovePointsRejectsABlankDestination` returns -1. `CaveCanEnterSelectionRejectsABlankDestination` returns 0. On main each read throws `IndexOutOfRangeException` |
| oracle, scenarios, frames | unaffected. No shipped map has a blank field. A destination of terrain 0 to 15 keeps its cost |
| persistence | unaffected. The change adds no stored state |

## 46. A random battle next to a blank field uses the battle field's terrain (issue 548)

**Original.** `TRndTacHsm.RandomMap` stores each neighbour terrain (`AoWTC.pas` 4192 to 4196) and replaces water, border, underground water and lava with the battle field (`AoWTC.pas` 4197 to 4201). Terrain -1 is not in that set. The weight loops then read `FTerrainWeights[TerrainType * 19 + I]` (`AoWTC.pas` 4361 and 4432). `FNeighborWeights` sits immediately before `FTerrainWeights`, so the indexes -19 to -1 read `FNeighborWeights[1]` through `FNeighborWeights[19]`. The resource placement then reads `FResources[FTerrain[I - 1] * 19 + J]` and calls `PlaceResourceUser` on that list (`AoWTC.pas` 4496 to 4506). A negative resource index takes a pointer from the bytes in front of `FResources`. That pointer is not deterministic.

**Port.** In the branch that keeps a land battle field, a neighbour whose terrain is below 0 takes the battle field's terrain before the weights and the resources are read. A sample that is still below 0, which is a battle field that itself has no terrain, is skipped. The weight read, the random draw, the resource list and `SetTerrain` do not run for that cell, and the loaded map terrain stays. A terrain of 0 to 15 keeps the original replacement and the original indexes. The port does not copy the neighbour-weight bytes into the terrain weights.

| layer | handling |
|---|---|
| product tests | `BlankTerrainIndexTests.RandomBattleNextToABlankFieldUsesTheBattleTerrain` starts a random battle on grass whose neighbours have no terrain. The seven samples are grass. On main the weight read throws `IndexOutOfRangeException` at `RandomBattleMapGenerator.RandomMap`. `RandomBattleOnABlankCentreKeepsTheLoadedMap` leaves every sample at -1 and the loaded map terrain unchanged, and it draws no weight. `RandomBattleWithEveryNeighbourBlankCopiesTheCentre` copies the grass centre onto every blank neighbour |
| oracle, scenarios, frames | unaffected. No shipped map has a blank field. A neighbour of terrain 0 to 15 keeps the original replacement |
| persistence | unaffected. The samples are computed for one battle and are not stored |

## 47. Global enchantments sort by owner and upkeep (issue 538)

**Original.** The owner and upkeep header buttons both toggle the enchantment-name sort
(`AoWMagic.pas` 390 to 407). The owner and upkeep cases of `SortGlobalEnchantments` are dead.

**Port.** The owner button toggles cases 2 and 3, and the upkeep button toggles cases 4 and 5.
Each header sorts its own column and carries the other two lists with it.

| layer | handling |
|---|---|
| product tests | `OriginalDialogBugTests.GlobalEnchantmentOwnerAndUpkeepButtonsSortTheirOwnColumns` checks both directions with three rows whose name, owner and upkeep orders differ |
| oracle, scenarios, frames, persistence | unaffected: the drivers do not press these dialog sort buttons |

## 48. The strength graph labels the strength maximum (issue 538)

**Original.** `TResultsWin.DrawStrength` draws with `FMaxStrength` and writes `FMaxStructures`
into the axis label (`AoWResultsWin.pas` 235 to 248).

**Port.** `ResultsWindow.DrawStrength` writes `_maxStrength` into `KeyMaximumLabel`.

| layer | handling |
|---|---|
| product tests | `OriginalDialogBugTests.StrengthGraphLabelsTheStrengthMaximum` selects the strength graph with different strength and structures maxima |
| oracle, scenarios, frames, persistence | unaffected: no compared fixture opens this graph with different maxima |

## 49. Campaign start requires a human player in the first scenario (issue 538)

**Original.** `StartCampaignJoin` scans players with the preview map's child count as the bound
(`E2GameFlow.pas` 73 to 76). A first scenario with no human player reads past the player list
and throws.

**Port.** The scan uses `Players.Count`. If no human player is present, the port records a load
failure that names the scenario and the missing human player, presents it through
`PresentLoadFailure`, disposes the preview, and starts nothing.

| layer | handling |
|---|---|
| product tests | `FileDialogPreviewErrorTests.AFactionStartWithoutAHumanPlayerReportsTheScenarioAndStartsNothing` loads a campaign whose first preview has only computer players |
| oracle, scenarios, frames, persistence | unaffected: no compared campaign start has a first scenario without a human player |

## 50. A unit spell dialog closes when its hero lookup fails (issue 538)

**Original.** `ShowUnitSpellCaster` guards two labels after `FindUnit`, then uses the hero for
casting cost and player mana (`aowMapEvents.pas` 919 to 934). A missing unit faults. The port's
typed lookup also returns null when the id names a non-hero unit.

**Port.** `MapEvents.ShowUnitSpellCaster` hides the dialog, ends its caster, clears
it, and returns when the hero lookup fails. `CastUnitSpellDialog.ClearCaster` accepts an already
clear caster, so the hidden handler and the explicit clear end it exactly once whether the
window was visible or hidden. The dialog shows no content.

| layer | handling |
|---|---|
| product tests | `OriginalDialogBugTests.UnitSpellDialogClosesWithoutACasterWhenTheHeroLookupFails` covers a missing id and an id held by a non-hero unit, with the loaded layout and its hidden handler, once visible and once hidden. It counts one end of the caster |
| oracle, scenarios, frames, persistence | unaffected: a compared run that reaches the original difference faults |

## 51. End turn ignores input with no seated player and leaves the button unchecked (issue 538)

**Original.** `TTBWindow.TurnButtonChange` reads the seated player without a check
(`AoWTBWindow.pas` 188 to 193). The port's Ctrl+E and Ctrl+Enter shortcut presses that button
while no player is seated during a classic computer turn or after a play-by-email handover.

**Port.** `TaskBar.TurnButtonChange` returns when `SeatedPlayer` is null after resetting the
button to unchecked. A shortcut or mouse press queues no turn event and leaves the button
unchecked.

| layer | handling |
|---|---|
| product tests | `EndTurnShortcutTests.ShortcutDoesNothingWithoutASeatedPlayer` presses one shortcut key with no seat. `MouseClickDoesNothingWithoutASeatedPlayer` clicks the same button once. Both check the unchecked state and empty token queue |
| oracle, scenarios, frames, persistence | unaffected: compared drivers call the rules' end-turn methods rather than this UI shortcut |

## 52. Songs sort by title and equal titles keep file-name order (issue 538)

**Original.** `TSoundDlg.FindFiles` takes directory order before it sorts song titles
(`AoWSoundDlg.pas` 179 to 203). The title quicksort also exchanges equal rows, so two equal
titles reverse their initial file order.

**Port.** `SoundDialog.FindFiles` orders by title with the original text comparison and uses the
file name only to break ties. Songs with equal titles keep file-name order on every host.

| layer | handling |
|---|---|
| product tests | `SoundDialogSortTests.UnequalTitlesSortByTitleBeforeFileName` reverses title and file-name order between two rows. `EqualTitlesKeepFileNameOrder` checks both the equal visible titles and the linked file list |
| oracle, scenarios, frames, persistence | unaffected: no compared run lists dialog songs |

## 53. The selected-unit background guard reads the sorted unit (issue 538)

**Original.** `TControlWin.DrawUnit` checks the alignment at the unsorted slot and draws the unit
at the sorted slot (`AOWControlWin.pas` 294 to 304).

**Port.** `ControlWindow.DrawUnit` checks the alignment of the same sorted unit it draws.

| layer | handling |
|---|---|
| product tests | `OriginalDialogBugTests.SelectedUnitBackgroundGuardReadsTheSortedUnit` constructs unsorted and sorted alignments on opposite sides of the background library count in both directions. It checks which unit draws and whether a background draws |
| oracle, scenarios, frames, persistence | unaffected: no compared selection reaches an out-of-range unsorted alignment with a different sorted alignment |

## 54. Combat exploration debug text names the disabled state (issue 538)

**Original.** The combat-map debug toggle writes `ExplorationEnabled` when it disables
exploration (`AOWMWindow.pas` 247 to 249).

**Port.** Both combat and strategic maps write `Exploration Disabled` in that state.

| layer | handling |
|---|---|
| product tests | `OriginalDialogBugTests.CombatExplorationDebugTextNamesTheDisabledState` presses the debug key on a combat map and checks the disabled state and message |
| oracle, scenarios, frames, persistence | unaffected: no compared fixture toggles this debug message |

## 55. The construct dialog closes when its unit is gone (issue 538)

**Original.** `TConstructDlg.UpdateConstructions` and `ConstructBtnClick` pass the result of
`FindUnit` to construction controls without a nil test (`AoWConstructDlg.pas` 77 to 94 and 142
to 167). A unit that leaves play while the dialog is open faults the info refresh or Construct.

**Port.** `Execute` checks the unit before it shows the dialog. A missing unit hides the window and
runs the guarded `Finish`, so the visible and hidden paths each release the new request once. The
info refresh and Construct read also hide the dialog and return. No construction info or command
runs, and no path re-shows a dialog whose request was cleared.

| layer | handling |
|---|---|
| product tests | `OriginalDialogBugTests.ConstructDialogExecuteClosesWhenTheConstructingUnitIsGone` calls `Execute` with a missing unit from both visibility states and checks the hidden window. `ConstructDialogClosesWhenTheConstructingUnitIsGone` covers the info refresh and Construct click after a live unit leaves play |
| oracle, scenarios, frames, persistence | unaffected: a compared run that reaches the original difference faults |

## 56. A terrain notice with no terrain changes nothing (issue 548, issue 578)

**Original.** `GetRndResource` reads `FResources[TerrainType]` (`HSEngine.pas` 4541 and 4546). `FResources` is a `TList` (`HSEngine.pas` 701). Terrain -1 reaches `TList.Get` with -1, and that raises a list error. `TMORTerrainControl.CreateMO`, `Place` and `PlaceClass` read `FResources[TerrainType]` in the same way and raise `EListError` on terrain -1 (`HSEngine.pas` 4592, 4612 and 4645). `TAbstractHexagon.ChangeTerrain` (`MAPOBJ.PAS` 709), `TAoWHexagon.ChangeTerrain` (`AoWHex.pas` 123) and `TAbstractRoad.ChangeTerrain` (`MAPOBJ.PAS` 852) enter `GetRndResource` when the sprite's own cell holds a terrain and the notice has none. `Place` is reachable through `StrategicMap.PlaceTerrain` and `FloodControl.Restore` only on a blank field that holds a road with no terrain hexagon under it: when Flood destroys the road, the field stores -1, and Restore then calls `Place` with terrain -1. Poison Plants, Holy Ground, Unholy Ground and Raised Mountain take the same route through `PlaceTerrain`. An error out of a terrain change or terrain placement is a clear bug of the original, so the port does not raise. This answer replaces the behavior that issue 501's fact pinned (`AValueAnswerAgainstAnEmptyNoticeReachesTheResourceLookup`, commit `85aa3694f`).

**Port.** A terrain notice with no terrain changes nothing on the field. The sprite stays, a road stays, and no resource is picked. `MapObjectResourceTerrainControl.GetRandomResource`, `CreateMapObject`, `Place` and `PlaceClass` return null when the terrain is below 0. Every caller of `Place` either discards the result or handles null (`AbstractRoad.ChangeTerrain`), and `PlaceClass` and `CreateMapObject` have no callers. `Hex.ChangeTerrain`, `AbstractHexagon.ChangeTerrain` and `AbstractRoad.ChangeTerrain` do not enter the body. A terrain-bound structure stores -1, and a recompute of that stored terrain keeps the image the structure already has. No draw path indexes an image list or a library with -1.

The editor clear brush does not reach the body. Edit mode makes `GetTerrain` return Keep, and the guard stays idle. A play-mode sender does reach it. `GameMap.ChangeTerrain` with -1 stores no terrain and sends the notice to every sprite. A proc change that hands back the stored -1 does the same. Freeze Water's callback tests the stored number (`FreezeWaterTokenEvent.TerrainChanged`, `GlobalTargetSpells.pas` 661), and -1 falls outside the ice terrains. Ice Storm answers snow, the border refuses at hex 0 (`BorderHx.pas` 95), the field returns to -1, and `IceStorm.StormTerrainChanged` tests the stored number (`Storms.pas` 373). Path of Frost tests the stored number the same way (`Troop.PathOfFrostTerrainChanged`, `Unit.PAS` 1066).

| layer | handling |
|---|---|
| product tests | `EmptyTerrainNoticeTests.AValueAnswerAgainstAnEmptyNoticeLeavesTheResource` sends the empty notice to a hexagon and a road whose own cell is grass. Both resources stay. `AProcChangeOverAClearedFieldRunsAProductTerrainChangedCallback` runs Freeze Water over a cleared field and places no ice. `AnIceStormGateFailureOverAClearedFieldEndsTheTerrainChangedCallback` ends with the field still clear and the border still in place. `BlankTerrainIndexTests` keeps the stored image through `SetRazed` on a farm, a mine, an altar, a tower, a teleport, a power node, a production place and a city, through `ExplorationSite.Update`, through `BuildingDone`, `ExecuteRebuild` and `ExecuteBuild`, and through `Activate` when no terrain validates. `PortReview578Tests.FloodRestoreOverRoadOnBlankFieldReturnsNullWithoutFault` floods and restores a road on a field with no hexagon under it |
| oracle, scenarios, frames | unaffected. No shipped map has a blank field. A notice of terrain 0 to 15 keeps the original replacement |
| persistence | unaffected. The change adds no stored state |

## 57. Cosmagic surgery drops each caster (issue 538)

**Original.** `TDeformFaceDlg.Execute` overwrites its retained caster without releasing it
(`AoWDeformFaceDlg.pas` 127 to 140). A failed target lookup calls `Finish` and leaves a visible
window in place. Its later hide calls `Finish` again and releases the cleared caster.

**Port.** A caster has no reference count (issue 334), so the dialog has nothing to release. A new
caster replaces the previous one. A failed lookup hides the window and clears the caster on the
visible path and on the hidden path. A later face draw or Cast press has no visible window and runs
no caster read.

| layer | handling |
|---|---|
| product tests | `OriginalDialogBugTests.CosmagicSurgeryClosesWhenTheReplacingTargetIsGone` replaces a caster with one whose target is gone from both visibility states. It dispatches a face draw and Cast press after the failure and reads a closed window |
| oracle, scenarios, frames, persistence | unaffected: no compared run replaces this dialog's caster and then hides it after a failed lookup |

## 58. The wizards tower completes a replaced event (issue 538)

**Original.** `ShowTower` overwrites its retained event without releasing it (`aowMapEvents.pas`
611 to 620). A second entry before a hide loses the dialog reference to the first event.

**Port.** An event has no reference count (issue 334), so nothing is lost. The replacement completes
the first event (section 168), except with `GateSwitches.EmulateOriginalBugs`. A later hide completes
only the new event.

| layer | handling |
|---|---|
| product tests | `OriginalDialogBugTests.WizardsTowerCompletesTheReplacedEvent` calls `ShowTower` twice before a hide. It checks one completion of the first event (none with the emulation) and one completion of the second event on hide |
| oracle, scenarios, frames, persistence | unaffected: no compared run replaces this dialog's event before a hide |

## 59. The spell book closes when its casting hero is gone (issue 538)

**Original.** `TSpellBook.ShowCasting` and `ShowCombatCasting` call `Reset` when the hero lookup
fails but do not hide an already visible book (`AoWSpellBook.pas` 531 to 579). `Reset` clears the
activation and hero. `ValidateHero` then answers true with no activation, and the face draw reads
the cleared hero.

**Port.** Both entries hide the book before `Reset` on a failed lookup. The book stays hidden, and
`Reset` clears the new activation. No face draw or casting command reads a cleared hero.

| layer | handling |
|---|---|
| product tests | `OriginalDialogBugTests.SpellBookClosesWhenTheCastingHeroIsGone` covers both entries from visible and hidden states. It checks the hidden book |
| oracle, scenarios, frames, persistence | unaffected: a compared run that reaches the original difference faults on a later draw or command |

## 60. A failed hero upgrade lookup completes its event (issue 538)

**Original.** `ShowHeroUpgrade` retains the event and its completion callback before `ValidateHero`
(`aowMapEvents.pas` 789 to 809). A failed lookup hides the dialog. The Hidden handler completes and
releases the event when the dialog was visible. An already hidden dialog raises no Hidden event, so
its callback never runs and its event reference stays held. The queued event-log renderer waits for
that callback before it pops the next record and unlocks the queue.

**Port.** The failure branch calls guarded `ClearHero` after the hide. The visible path completes
the event in the Hidden handler, and the explicit clear is inert. The hidden path completes it in the
explicit clear. Both paths complete it once and let the event queue advance.

| layer | handling |
|---|---|
| product tests | `OriginalDialogBugTests.HeroUpgradeCompletesWhenTheHeroIsGone` calls the entry with a missing hero from both visibility states. It checks the hidden window, one completion |
| oracle, scenarios, frames, persistence | unaffected: a compared run that reaches the original difference stalls its event queue |

## 61. City negotiation closes when its city is gone (issue 538)

**Original.** `ShowCityNegotiation` retains the negotiation event and then reads `Town.FRace` and
the city action images without a nil test (`aowMapEvents.pas` 975 to 996). A hex with no city faults
after the event is retained, leaving its completion callback uncalled.

**Port.** A missing city hides the dialog and runs guarded `FinishDialog` before returning. The
visible path completes the event in the Hidden handler, and the hidden path does so in the
explicit finish. Both paths complete it once and show no city negotiation content.

| layer | handling |
|---|---|
| product tests | `OriginalDialogBugTests.CityNegotiationCompletesWhenTheCityIsGone` calls the entry for an empty hex from both visibility states. It checks the hidden window, one completion |
| oracle, scenarios, frames, persistence | unaffected: a compared run that reaches the original difference faults |

## 62. A unit level, a spell level and a city size stay inside 1 to 4, and breath skips the attacker's hex (issue 564)

**Original.** `TUnitResource.FLevel` is a byte at id 20 (`UnitRes.PAS` 171). `TSpell.FSpellLevel` is a byte at id 17 (`Spells.PAS` 41). `TCityResource.FSize` is the count of terrain cells whose terrain is at least 0 (`City.pas` 2664 to 2666). None of the three stores checks the range. The production counts (`City.pas` 309), the research counts (`Spells.PAS` 2178) and the city price tables (`City.pas` 375 to 377) are `array[1..4]`. A level or a size outside 1 to 4 reads past that array. `BreathDirection` is `array[1..60]` (`AoWTC.pas` 607). Hex number 0 is the attacker's own hex and is not a legal index. `EvalBreath` (`AoWTC.pas` 1139), the ranged strike (`CombatTE.pas` 1466 and 1486) and `CalculateRangedPath` (`AoWTC.pas` 2906) read `BreathDirection` with the hex number. The path marker (`AoWTC.pas` 4890) indexes `BreathHN` as hex number times 12, which stays inside the 72 entries only for hex numbers 1 to 6. Hero level is a different field. `THero.FLevel` is stored at id 22 (`Hero.PAS` 1650) and `GetUnitLevel` returns it (`Hero.PAS` 680). `TLeader` uses that same field.

**Port.** A load refuses a unit level, a spell level or a city size outside 1 to 4. The message names the value and the field. A named unit, spell or city is named in the message. A spell slot in a document names its `Spell` number. A unit or a city with no name names its list position when the document path is an array item. An object load through `PersistFields` does not receive that position, so a nameless unit or city names the class. That is the limit of this check. The refusal is `ConversionException` with `Codes.Range`, the loader's existing error. An absent own-format member installs 0, the reader fallback, and 0 is refused. A game-set file does not run the content rules, so the same check runs in `PersistFields` while the object loads. Spell slots in a document carry no `$class`, so the `GamePack` rule reads `RegisteredSpells`. A session saves only after the game set loaded the spell levels. An unloaded slot stays at `SpellLevel` 0, and the save boundary refuses it by slot id. The check stays, so every own file stays loadable. Hero level is not capped. The three index sites keep the plain index, because a value outside 1 to 4 no longer reaches them. Breath aim skips hex number 0 and any hex number above 60, and the direction table stays. A failed aim creates no effect for that strike and advances the strike index once. The token reaches `Done` when the index meets the strike count and no effect remains. `EvalBreath` returns 0 before it scores the path. The original faulted on that input, so no compared result depends on the old score. Shipped breath reaches 4 hexes, and radius 4 ends at hex number 60 (`HexGeometry.RadiusToHexNumberTable`). A mod that gives breath a longer reach gets no cone past hex 60, because the table has no row there. The path marker draws the cone only for hex numbers 1 to 6, the leading cell a successful aim stores on the path.

| layer | handling |
|---|---|
| product tests | `LevelCapTests` refuses 0 and 5 for a unit level, a spell level and a city size, once through the original image, once through the own document and once through the file boundary. `HeroLevelAbove4Loads` loads a hero at level 5. `ShippedUnitsSpellsAndCitiesStayInside1To4` loads the installed unit list, spell list, city resources and heroes. `BreathOwnHexTests` runs `EvalBreath`, `CalculateRangedPath`, `NextStrike` and the path marker on the attacker's hex, and `EvalBreath` on hex number 61. On main each of those breath reads throws `IndexOutOfRangeException`. `TokenEventFailureTests.ABreathOnTheSourceHexSkipsTheConeAndKeepsTheStrike` runs one step and reads `Retry`, no effect, move points 0 and no dialog. `ABreathOnTheUnitsHexFinishesWithNoCone` and `AModBreathPastHex60FinishesWithNoCone` run the executor to completion, pump each effect frame, and read `Done`, no dialog and no error log. `BreathOwnHexTests.EvalBreathSkipsAFailedAimBeforeScoringThePath` returns 0 for an own-hex target and for hex number 61 and leaves the value unchanged. `ANamelessUnitNamesItsListPositionAtTheFileBoundary` and `ANamelessCityNamesItsListPositionAtTheFileBoundary` name list position 0. `ANamelessUnitLoadNamesTheClass` and `ANamelessCityLoadNamesTheClass` name the class and do not name a list position. `AnUnloadedSpellSlotIsRefusedWhenASessionSaves` refuses `SpellLevel` 0 by the written slot id and writes no bytes |
| oracle, scenarios, frames | unaffected. Every shipped unit level, spell level and city size is inside 1 to 4. The 50 shipped heroes use the hero level field, from 1 to 6, and no leader is shipped. No oracle trace aims breath at the attacker's hex |
| persistence | unaffected for a shipped file. A document whose unit level, spell level or city size is outside 1 to 4 is refused by the content rules, including converter check |

## 63. A command, a report and a spell caster have no reference count (issues 559 and 334)

**Original.** Commands, combat actions, reports, battle logs, spell casters, unit selectors, ability activations and network packages carry a reference count. Every owner takes a reference and gives it back, and the last one runs the destructor. For most of these classes the destructor only frees memory. A throw while a factory fills such an object is a fault that ends the process, so the original runs no release on that path.

**Port.** The counts are gone. An object that only holds memory has no end step, so a factory that throws leaves nothing behind. Where the end of an object is a moment of the game, one owner says it:

- `TokenExecutor` ends a token event after its last run, and ends the events that wait when it ends itself. That stops the sound and takes the picture of the event, and a global enchantment that never became active ends there.
- A `UnitSpellTokenEvent` and a `UnitSpellCaster` hold their target units until they end. The window or the input that shows a caster ends it.
- A `UnitSelectionActivation` ends its unit selector, and the window that shows the activation ends the activation.
- A caster or an activation that no window took ends with the caller that handed it over: nothing listens, the handler throws, or the window throws while it opens. Such a window closes.

A combat action that throws in its run after the battle log took it stays in the battle log, as in the original. `Spell.CreateCombatAction<TAction>` casts the built action, so a wrong class throws `InvalidCastException`.

Three more counts of the original are gone:

- `RaceResource`, `FaceResource`, `ItemGraphics` and `UnitGraphicsResource` count the sprites and windows that show their pictures. The original drops the pixels of a library with its last user. The port opens a library when its first picture is read (`NamedImageLibrary`) and keeps it until the engine ends. All pictures of the four classes take about 21 MB. A picture is good for as long as the engine runs, so `RaceResource.GetFace` hands out no picture of a closed library. A race that is not enabled shows its pictures too, such as the picture of its city, its flag and its battle sign. In the original only an enabled race keeps its library linked.
- `SampleData` counts the samples that play a file. In the port the samples that play the same file at the same time share its data, and the data goes with the last of them. The mixer holds the data of each voice, so no sound loses its data while it plays.
- `PlayerCommunicationControl` counts the code that uses it. In the port the `PlayerCommunicator` of the map holds the control, and the next control takes its place. The control owns no connection, so nothing ends with it.

| layer | handling |
|---|---|
| product tests | `CombatActionFactoryTests` covers the cast and the action that throws in its run. `NetworkTroopHoldTests.AValidatedUnitSpellHoldsItsTargetUntilItEnds` covers the hold of a spell event. `LocalPlayerInputTests` covers a caster and an activation that no window took. `StormResource676Tests` covers the sound and the pictures of an event that ends early. `NamedImageLibraryTests` covers the first and the later readers of a library and a missing file. `HeldAudio623Tests` covers the shared sound data, and `MapNetSoundConstructionTests` the control of a map |
| oracle, scenarios, frames | unaffected. The moments that a compared run sees are the same |
| persistence | unaffected. No count is stored |

## 64. Day 1 drops the detached leader from the heroes list (issue 343)

**Original.** On day 1 of a non-campaign game whose leaders are not fixed, `Player.StartDayAfterChildren` sets `Leader.Owner` to null and calls `Heroes.RemoveChild` with the player (`Player.PAS` 983 to 1011, the port at `Player.cs`). `HeroList` admits a `Hero` only, so the remove drops nothing. Continuous play keeps the detached leader in `Player.Heroes`. The save writes `Leader` and does not write `Heroes`. `Hero.Activate` inserts a hero into that list only when the player and the owner are both set, so a reload of the detached leader leaves the list empty.

**Port.** The same day-1 path passes the leader to `RemoveChild`. Continuous play drops the leader, and a reload already lacks it. The leader field stays. A campaign, a game with fixed leaders, and any later day leave the list alone. Under the emulation switch the call still passes the player, so the leader stays in the list.

| layer | handling |
|---|---|
| product tests | `Day1LeaderRemovalTests` pins the drop on day 1 and the kept leader under the switch. A later day, fixed leaders and a campaign keep the leader |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so day 1 leaves the detached leader in the list as the original does |
| persistence | unaffected. The save writes `Leader` and does not write `Heroes`. The load path does not run this day-1 call |

## 65. A load keeps a detached hero in its saved group (issue 343)

**Original.** `Hero.Activate` clears `GroupId` when `Owner` is null, before `Troop.Activate` (`Hero.PAS` 761, the port at `Hero.cs`). `Troop.Activate` adds the unit to `AIGroupManager` only when `GroupId` is not 0 and that group is already stored. A detached leader and a released hero therefore load outside the group. Continuous play left the saved id in place, and the unit stayed in the group.

**Port.** While the engine is loading a map and the emulation switch is off, the clear is skipped when `AIGroupManager` already holds that group. `Troop.Activate` then adds the unit. A missing group still clears the id. An activation in play, with the load bit clear, still clears it. Under the emulation switch the clear stays.

| layer | handling |
|---|---|
| product tests | `DetachedHeroGroupTests` pins the kept group on a load, the cleared id under the switch, the cleared id in play, and the cleared id when the group is missing |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so a load still clears a detached hero's group |
| persistence | unaffected. The save already writes `GroupId`. This path changes activation only |

## 66. An army activates its units from the first index up (issue 343)

**Original.** `Army.Activate` walks `Units` from the last index down to 0 and activates each unit that is not yet activated (`Army.PAS` 870, the port at `Army.cs`). `Troop.Activate` appends the unit to its AI group and to `UnitControl`. A reload of one army therefore stores that army's units in reverse. `Unit.Activate` disposes a unit that has no resource (`Unit.PAS` 2110). Removing that unit from the live list skips the unit after it.

**Port.** With the emulation switch off, `Army.Activate` copies the units in index order and activates that copy from the first index up. The copy still holds every unit, including the one after a unit that disposes itself. `Army.SetBehavior` and `AIGroup.AddUnits` keep their own loops. With the switch on, the live descending loop stays.

| layer | handling |
|---|---|
| product tests | `ArmyActivationWalkTests` pins the ascending group order, the descending order under the switch, and the unit after a disposed unit on both paths |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so an army still activates from the last unit down |
| persistence | unaffected. The save writes the army's children in stored order. This path changes activation only |

## 67. A load keeps an empty AI group (issue 343)

**Original.** `AttachToEngineAfterChildren` calls `Activate` and then `ValidateEmpty` (`AIGroup.PAS` 515, the port at `AIGroup.cs`). `ValidateEmpty` sets `Empty` and calls `Release` when the group has no units and no transporter. `Release` drops the reference count to 0 and disposes the group. A reload therefore drops an empty group that continuous play still holds.

**Port.** While the engine is loading a map and the emulation switch is off, the attach skips `ValidateEmpty`. The `Empty` flag stays unset and the group stays in play. The port has no reference count for a group (issue 334). An empty group leaves play in `ValidateEmpty`, or at the end of the last `AIGroupHold` when some work holds it. An attach with the load bit clear still validates, and so does an attach under the emulation switch. `AddUnit`, `DeleteUnit`, `Army.SetBehavior` and `AIGroupManager.CreateGroup` are unchanged.

| layer | handling |
|---|---|
| product tests | `EmptyAIGroupLoadTests` pins the kept group on a load, its end under the switch, its end in play, the group that stays after a later `AddUnit`, and its end when `DeleteUnit` empties the group after the load. `AIGroupHoldTests` pins the holds |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so a load still releases an empty group |
| persistence | unaffected. The save already writes the group. This path changes the load attach only |

## 68. A load keeps the stored group status and the stored orders (issue 343)

**Original.** The save does not write `AIGroup.Status`, `AIGroup.UnitOrder`, `HeroControl.HeroOrder` or `Player.StructureOrder`. A reload rebuilds them. The attach sets `Activated` on a group. Activation appends units, heroes and structures in the order it walks them. `Done` and `Split` from the previous day are gone.

**Port.** Own format version 10 stores the four members when the emulation switch is off. `Status` is stored even when it is empty. An id list is stored only when it holds an id. A load keeps each present member and does not write the live field during the read. `StrategicMap.Activate` applies them after `base.Activate` and before `StartLoadedMap`, only when the switch is off and the day is not 0. The stored ids move to the front through `MoveChild`. An id the live list does not hold is skipped. A live id the stored list omits stays after the stored ids. The stored status is assigned after the move, so the move does not leave `Changed` in place of the stored status. The schema set name is `AIGroupStatusElement`, the stored name, the same way `Army.Mode` binds `ArmyModeElement`. The original image cannot carry a present member. `--allow-lossy` drops each one and returns exit code 3. `PrisonersArmy.Items` has no projection and stays a hard refusal. Ids `1073741829` and `1073741830` were reserved for the `Player.Heroes` order remainder and the enchantment-order remainder. Version 10 does not write them. Version 11 writes them, and section 70 records that set. Under the emulation switch the writer omits the members and a load skips a present one.

| layer | handling |
|---|---|
| product tests | `StoredMemberLoadTests` pins the status and the three orders, the pending holder, the reorder edges and the emulating skip. `PortProjectionTests` pins the reserved ids, the lossy drop and the strict refusal |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so a save omits the members |
| persistence | qualified. The own document stores the members. Strict export still refuses a present one |

## 69. A played-save load keeps a missing savings budget (issue 343)

**Original.** `AIBudgetManager.AttachToEngineAfterChildren` constructs an `AISavingsBudget` whenever the player is not human and the budget list has none. A played save that never had one gains one on the next load.

**Port.** With the emulation switch off, a load whose day is not 0 does not construct a savings budget the loaded list lacks. `FindChild` still assigns `DefaultBudget` when the list has one. A day-0 load still constructs one, and so does an attach while `LoadingHsm` is clear. With the switch on, the attach constructs one as before. `RequestBudgetExpense` and `BudgetExpenseMade` already leave a null budget alone and spend the pool.

| layer | handling |
|---|---|
| product tests | `SavingsBudgetLoadTests` pins the played-save skip, the kept budget, the day-0 construct, the play construct and the emulating construct |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so a load still constructs the budget |
| persistence | unaffected. The save already writes the budget list. This path changes the load attach only |

## 70. A load keeps the orders activation rebuilds (issue 343)

**Original.** Several player lists are filled by `AddChild` or `Add` during activation. The engine walks children from the last down, so a load appends those lists in the reverse of the stored child order. `Player.AIGroups` is that reverse of the manager list, and a later `SortOnProcessPriority` plus a new group leaves an order the manager list does not hold. `Player.Heroes` is filled from `Hero.Activate` and from `Hero.SetPlayer`, which does not follow `HeroControl.HeroOrder`. `Player.Armies` is filled from `Army.Activate`. `UnitControl.Units` is append order from `RegisterUnit`, and a load registers units in the activation walk. `PlayerMagicControl.Enchantments` is a stored child list, and the resume order still differs from play, so the child list alone does not keep the play order. `OutOfMana` walks that list from the end and keeps the higher index on an equal upkeep. `UpdateSkirmishGroups` walks `Player.AIGroups` from the end and sorts candidates with a compare that exchanges equals. `FindAvailableTransporter` walks `Player.Armies` from the end and returns the first free transporter. `CastSpellAIPlayerAction` walks `Player.Heroes` from the first index.

**Port.** Own format version 11 stores `Player.HeroesOrder` (`1073741829`), `PlayerMagicControl.EnchantmentOrder` (`1073741830`), `UnitControl.UnitOrder` (`1073741831`), `Player.GroupOrder` (`1073741832`) and `Player.ArmyOrder` (`1073741833`) when the emulation switch is off. An empty list is absent, except `Player.HeroesOrder`. That member is written for every player, Independent included, and an empty list is written as an empty list. A present list is membership. With the switch off, the stored-load fixup removes from `Player.Heroes` every rebuilt hero the stored list does not name and unregisters that hero's power source, then applies the order. An absent list is not membership. An older document omitted the empty list, and a load of that document leaves the rebuilt heroes in place. A load keeps each present member and does not write the live field during the read. `StrategicMap.Activate` applies them in `ApplyStoredMembers`, beside the version 10 orders, after `base.Activate` and before `StartLoadedMap`, only when the switch is off and the day is not 0. An army key is the first unit id, or a negative packed location when the army has no unit. `Player.ProductionControls` is not stored. Play appends a structure and its control in the same `Activate` or `SetPlayer` call, so the control order is the relative structure order. After the stored structure order is applied, the load moves each structure's control to that position. Income is a sum. Power is a sum. Neither scan reads those lists for a first match.

`Troop.Deactivate` unregisters a troop from `UnitControl` and from enchantments while the save tree keeps the troop. `Army.Deactivate` removes an army from its player list while the tree keeps that army. A save taken in that state gains rebuilt members on a load, and an order remainder leaves them after the stored prefix. The corpus boundaries follow `NewDay` and hold no such deactivated troop. Hero order stays safe because its stored list is membership.

| layer | handling |
|---|---|
| product tests | `StoredMemberLoadTests` pins the five orders, the emulating omission, the production-control rebuild, an explicit empty hero list and a named Independent hero. `PortProjectionTests` pins the drop projection. `StoredNameBindingTests` lists the pending fields |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so a save omits the members |
| persistence | qualified. The own document stores the members. Strict export still refuses a present one |

## 71. A load rebuilds fog for the seated player (issue 343)

**Original.** `FogCount` is byte 2 of a field's flags. No save stores it. A load builds the plane while the map is still seated on Player1, the constructor seat. The playing seat is written afterwards, and a seat that did not change does not walk. The plane keeps Player1's sight. The seated player's fog answer reads that plane. Another player's answer walks sight and does not.

**Port.** With the emulation switch off, once the loaded seat is final, the map forgets every remembered unfog radius, clears the fog on each level and runs the visibility walk for that seat. The turn loaded-map start and the simultaneous loaded-map start do this after they seat the local human. A resumed day does it after the boundary seat is written and before the boundary snapshot. Day 1 keeps the constructor seat and rebuilds that seat, which is the sight activation already built. This rebuild writes only the unstored fog plane. Its visibility walk leaves every stored explored bit as the save held it. With the switch on, the plane stays as the load built it and the original visibility walk can set explored bits.

| layer | handling |
|---|---|
| product tests | `SeatedFogLoadTests` pins a reload seated on Player2 against continuous play, the emulating load that keeps the constructor plane, and preserved explored bits during the rebuild |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so a load keeps the constructor-seat plane |
| persistence | unaffected. The save still omits `FogCount`. The rebuild reads armies, structures and watchers the save already stores |

## 72. An original-format save cannot carry hero membership (issue 343)

**Original.** The image does not write `Player.Heroes`. `Hero.Activate` adds a hero to that list and registers its power source when `Player` and `Owner` are both set. Play's emerge path does not take that add. `MakeHeroEmerge` places the hero as Independent, and `SetPlayer` returns without adding when the player is already Independent. From day 16 of the `large` port recording, the save no longer holds `EmergingHeroId` 252 and the emerge log for Borak is gone. Continuous play still leaves unit 252 out of every hero list. A load of that image has nothing that separates him from a map-placed Independent hero.

**Port.** Option A applies a load fix to an original-format save when the image holds the state the fix reads. Hero membership is not in that image. The own document stores it, and section 70 records the fix. The document version stays 11. An absent `HeroesOrder` and a stored empty list are different shapes of that version. A new version refuses every existing version 11 document, and this repository loads version 11 only. An original-format load still registers the emerged hero. The widened `large` resume is the count. Day 11 starts at seat 0 heroes `[]` and 7 power sources, and the load resumes at `[252]` and 8. Each later day through day 20 adds one power source for each extra Independent hero. The day-16 load adds 7 heroes and 7 power sources.

| layer | handling |
|---|---|
| product tests | `StoredMemberLoadTests` pins the own-document cases. No test claims an original-format load drops Borak |
| oracle, scenarios, frames | an own-format resume uses the stored list. An original-format load keeps the activation registration |
| persistence | known limit of option A. The original image has no membership member |

## 73. A new day refreshes troop strength caches (issue 343)

**Original.** `Troop.Changed` recomputes `AbilityAttack`, the ability defense, resistance and damage values, the offensive strength bytes and the defensive strength. Activation calls it. Play also changes morale, abilities and hit points without calling it on every path. The cached values then stay from an earlier state while a load recomputes them from the save. `Player.UpdateTurnInfo` reads those caches through `GetStrengthMax`, and `AIGroupProductionControl` remaining strength reads them through the AI strength comparisons.

**Port.** With the emulation switch off, `PlayerControl.NewDay` calls `UnitControl.RefreshStrengthCaches` after `Players.EndUpdate`, just before it returns. `StrategicMap.StartLoadedMap` calls it after activation, stored-member fixups and `BeforeStartLoadedMap`, and before the resume hook. `Troop.RefreshStrengthCache` recomputes the offensive and defensive strengths and the enchanted flag. `Unit.RefreshStrengthCache` also recomputes the four ability-stat caches. These calls update no morale or visibility state and send no change notifications. Continuous play and a load therefore rebuild every cache from the same unit state before the next turn and before the segment boundary snapshot. This is a boundary fix. A writer that skips `Changed` leaves the cache stale until the next `NewDay`, so a save taken mid-day can still diverge when `StartLoadedMap` refreshes it. That limit is a later item. With the switch on, the day start leaves the caches stale as the original does.

| layer | handling |
|---|---|
| product tests | `TokenInjectorTests.NewDayRefreshesStaleStrengthCaches` pins the refresh, `LoadedMapRefreshesStaleStrengthCachesBeforeTheResumeHook` pins the loaded-map path, and `EmulatingNewDayKeepsStaleStrengthCaches` pins the original stale values |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so their saves and AI decisions keep the original cache behavior |
| persistence | unaffected. These are runtime caches, and the save still omits them |

## 74. A killed troop's unit enchantments lose their source (issue 343)

**Original.** `Troop.Killed` unregisters each enabled unit enchantment from its source player but leaves the ability and its `Source` on the troop. Continuous play no longer charges that player upkeep. A later load activates the stored ability and registers it again, so the resumed game charges upkeep before the same death path runs. In the `magic` recording, unit 116 leaves enchantment id 33554433 on player 2 in this state.

**Port.** With the emulation switch off, `Troop.Killed` sets each unit enchantment's `Source` to -1 after the unregister walk. The dead troop keeps its enabled ability and combat behavior, but a later activation has no source player to register. With the switch on, the ability and its source remain, and a load repeats the original registration.

| layer | handling |
|---|---|
| product tests | `FiveSiteTroopDisposalTests.KilledDetachesUnitEnchantmentsFromTheDeadTroop` checks the kept ability and detached source, and `EmulatingKilledKeepsUnitEnchantmentsOnTheDeadTroop` checks the emulated retention |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so a dead troop keeps its stored enchantment and a load registers it |
| persistence | qualified. A port-mode save of the dead troop keeps the ability and stores source -1. An emulated save keeps the original source |

## 75. A production control belongs to a player's list once (issue 343)

**Original.** Owner changes can add the same production control to one player's `ProductionControls` more than once. `ProductionControlList.Remove` deletes only the first copy, so a later owner change can leave another copy on the old player's list. `AIBudgetManager.UpdateProductionUpkeep` then charges production upkeep to both players, while a load registers the control only on its current player. In the `small` recording, Mandora at (23, 24) changes owners and holds a duplicate registration from day 16.

**Port.** With the emulation switch off, `ProductionControlList.Add` returns the existing slot when the control is already present. `Remove` deletes every copy and returns the first slot it found. With the switch on, an add appends a duplicate and a remove deletes only the first copy, as the original does. The production-control list is runtime state and no save member changes.

| layer | handling |
|---|---|
| product tests | `StoredMemberLoadTests.ProductionControlListKeepsSingleMembershipAndRemovesEveryDuplicate` pins a duplicate add, removal of all copies, and both original behaviors under the switch |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so duplicate production registrations and their upkeep remain |
| persistence | unaffected. The list is rebuilt by activation and is not stored |

## 76. A day boundary refreshes crop income (issue 343)

**Original.** `PlayerCropStructure.UpdateIncome` removes the merchandise bonus when a city starts an upgrade. Continuous play can hold the previous bonus until a later update, while a load recomputes income during activation. `Player.UpdateTurnInfo` and `AIBudgetManager.UpdateBudgets` then read different `Player.Income` values on a resume. On `large`, the difference is 4, 8, 10 or 6 gold on six boundaries. The campaign cases also hold income from before a player-type change, so a load applies the CPU5 multiplier to a different cache.

**Port.** With the emulation switch off, `PlayerControl.NewDay` calls `RefreshCropIncome` for every player beside the troop-cache refresh. `StrategicMap.StartLoadedMap` does it after `BeforeStartLoadedMap`, so a campaign host's final player type also decides the income. The next turn and the boundary snapshot use income from the current production state. The existing per-player `NewTurn` refresh remains. With the switch on, the stale bonus remains until the original update paths run.

| layer | handling |
|---|---|
| product tests | `TurnIncomeRefreshTests.NewDayRefreshesCropIncomeBeforeTheNextTurn` pins the day-boundary value, `NewDayAppliesTheCurrentPlayerTypeToRefreshedIncome` pins a player-type change, and the existing `NewTurn` tests pin the credit under both switch states |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so their saves and AI budgets keep the original income cache behavior |
| persistence | unaffected. `Income` is a runtime cache and is not stored |

## 77. An own save keeps the army's independent relation (issue 343)

**Original.** `Army.IndependentRelation` is runtime state and is not in the save. `Army.UpdateIndependentRelation` derives it from the unit races and alignments, with the map field's relation as the fallback when the units have no shared race. The field in turn reads the army's current relation. A load starts that field without the old value and derives -3 for the mixed Unaligned defenders on `underground`, while continuous play holds 6 in the traced combat. The own save therefore cannot rebuild the play value from stored state alone.

**Port.** Own format version 11 stores `Army.IndependentRelation` as port member 1073741834 when the emulation switch is off and the relation is not the default -1. `StrategicMap.ApplyStoredMembers` applies it after activation and the player order fixups. Copy and assignment apply it at their completion, so a copied army keeps the relation instead of falling back to the default. `Army.Clear` resets the relation to -1, so assignment into a reused army does not retain the target's relation when the source omits the member. An absent member on a fresh load leaves the recomputed relation, so an original-format load keeps its previous behavior. With the switch on, a save omits the member and a load skips a present one. Strict export drops the member through the existing port projection and reports the loss. The race Human is the relation 0. Versions 11 to 16 left that zero out as if the army had no relation, so such an army took the recomputed relation after a load. Version 17 stores it.

| layer | handling |
|---|---|
| product tests | `StoredMemberLoadTests.AnArmyKeepsEachRelationThroughADocument` pins the relation 0. `StoredMemberLoadTests.ArmyIndependentRelationRoundTripsTheStoredValue` pins storage, application, and the emulating omission and skip. `ArmyAssignmentUsesTheDefaultWhenTheRelationIsAbsent` pins the reused-army default. `PortProjectionTests` pins the drop projection |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so a load recomputes the relation as the original does |
| persistence | qualified. The own document stores the member. Strict export still refuses a present one |

## 78. A scale chosen in the video dialog replaces the play scene (issues 579 and 815)

**Original.** `TVideoDialog.ApplyBtnClick` stores the selected list entry in `FDisplayWidth` and `FDisplayHeight` and calls `ChangeResolution` with that size (`AoWVideoDlg.pas` 212 to 224). From a window, the swap handler replaces that size with the scene stored at the start of play when resolution switches are allowed (`AoWUnit.pas` 448 to 460). The chosen entry is ignored on that path. Already in full screen the entry takes effect, but a later Alt+Enter reads the startup scene again.

**Port.** Issue 579 kept the chosen size across the swap. Issue 815 replaces that size with a scale. `ApplySelectedMode` stores the scale and calls `SetPlayScene` before `ChangeResolution`, from a window and from full screen. Full-screen play is the real window output divided by the fitted scale, and a later Alt+Enter keeps the choice on both paths. The title scene remains a mark. Large Title Screen selects its wide output rule or the game's chosen scale (`FullscreenTitleSize`).

| layer | handling |
|---|---|
| product tests | `TitleSceneSizeTests.ApplyingScaleInFullScreenChangesTheRunningLayout` pins the live scale and layout. `DesktopWindowTests.TheVideoDialogSwitchesBetweenFullScreenAndTheWindowAndBack` pins both mode switches and the scale across Alt+Enter |
| oracle, scenarios, frames | unaffected. Those runs do not open the video dialog |
| persistence | unaffected. `Video/Scale` and `Video/Display Mode` are settings. The exit write stores the choices unless a command-line switch forced them for the run |

## 79. A stored scale or explicit scene is fitted to the current output (issues 579 and 815)

**Original.** `TMainForm.FormCreate` writes the registry display size onto `DXDC` (`AoWUnit.pas` 297 to 308), and the mode switches pass the display or scene size directly to DirectDraw. DirectDraw changes the monitor's video mode to that size.

**Port.** The port uses borderless full screen and never changes the monitor's video mode. `IDisplayHost.RequestedScale` keeps the player's preference and `IDisplayHost.Scale` fits it to the current output. A resize takes the largest scale that fits while the minimum holds, and restores the preference when the output grows. The stored scale is not rewritten by that fit. An old width and height migrate through one normalization that treats a missing, zero, negative or damaged pair as 640 by 480. A windowed pair keeps its size at scale 1 and is raised to the minimum when needed, while a full-screen pair takes the exact or nearest scale. Full-screen play, the title and explicit scenes use the real window output rather than the desktop panel, so a notch or compositor cannot leave large black bars. An explicit scene such as the pyre keeps the older rule: a size that fits the output is used as is, otherwise the largest listed size that fits is used, otherwise the title rule size is used. `VideoDialog.DesktopChanged` recomputes the applied picture without rewriting the preference.

| layer | handling |
|---|---|
| product tests | `TitleSceneSizeTests.StoredScaleIsFittedForTheRunAndRestoredWhenTheDesktopGrows` pins the cap, the stored preference and the restore. `TitleSceneSizeTests.FullScreenUsesRealOutputAtEveryScale` and `FullScreenOutputChangeResizesTheGameAndTheTitle` pin output shorter than the panel and later output changes. `VideoSettingsTests.Legacy1920By1080On3840By2160BecomesScaleTwoFullScreen` pins migration. `VideoSettingsTests.HeadlessHostFollowsOutputResizeAndRestoresThePreferredScale` pins window fitting |
| oracle, scenarios, frames | unaffected. Their scale fits the fixture output |
| persistence | unaffected. The stored preference survives a temporary fit |

## 80. Map mouse handlers guard off-map hex coordinates before reading a field (issue 578)

**Original.** `THSMapMouse.GetXhx` and `GetYhx` compute the column and row separately (`HSEngine.pas` 3540 to 3569). In the top 16 pixels of an odd column on row 0, or past the bottom of the map, `Xhx` is valid while `Yhx` is -1. Several mouse handlers test only `Xhx <> -1`, or test neither coordinate, before calling `MapContainer.GetField(Xhx, Yhx, L)`: `TCombatUnitSelectionControl.MouseDownEvent` (`AoWTC.pas` 3100, 3127, 3153 and 3171), `TCombatUnitSelectionControl.ExecuteMoveSelection` (`AoWTC.pas` 2982 and 2996), `TAoWHSMap.MouseMoved` (`AoWHSMap.PAS` 2478), `TSelectedArmy.MouseDownEvent` and `SelectPath` (`Army.PAS` 3819, 3851 and 3876), `TMoveSelector.SelectPath` (`Structur.PAS` 4202), `TAoWHSMapMouse.DblClick` (`AoWHSMap.PAS` 1203) and `THSMapMouse.MouseDown` through `SelectLocation` (`HSEngine.pas` 3586). With `Yhx` at -1, `GetField` reads memory in front of the map level's field block.

**Port.** Each site guards `HexY != -1` (and `HexX != -1` where the original omitted both) before calling `GetField` or `CalculateMovePath`. Where the original result is defined with `HexY == -1`, the port keeps it: a plain left click in `CombatUnitSelectionControl.MouseDownEvent` with `CurrentMove == -1` still enters `ExecuteMoveSelection` (`AoWTC.pas` 3169), a non-seated click still calls `UnselectLocation` (`AoWTC.pas` 3173), and a right click in `HexSpriteMapMouse.MouseDown` still calls `UnselectLocation` (`HSEngine.pas` 3594).

| layer | handling |
|---|---|
| product tests | `PortReview578Tests.CombatPlainClickWithLockedNearestUnitOnTopOddPixelRunsExecuteMoveSelection` pins the defined `ExecuteMoveSelection` path. `CombatNonSeatedClickOffMapUnselectsWithoutOutOfRangeRead`, `HexSpriteSelectionSelectLocationGuardsNegativeHexY`, `AowHexSpriteMapMouseDoubleClickGuardsNegativeHexY`, `SelectedArmyShiftClickGuardsNegativeHexY`, `SelectedArmyCtrlClickGuardsNegativeHexY`, `SelectedArmySelectPathGuardsNegativeHexY`, and `MoveSelectorSelectPathGuardsNegativeHexY` pin the guards on every other site |
| oracle, scenarios, frames | unaffected. No compared input clicks an off-map `HexY == -1` pixel on these handlers |
| persistence | unaffected. The guards add no stored state |

## 81. Reflecting pools center in stable list order (issue 578)

**Original.** `ComparePools` returns `Integer(Item1) - Integer(Item2)` (`ReflectingPool.pas` 97), so `TReflectingPool.NewFrame` cycles the camera across reflecting pools in heap-address order (`ReflectingPool.pas` 110).

**Port.** `ReflectingPool.NewFrame` does no sort, so pools keep their deterministic insertion order from `ListReflectingPools`. Camera centering is presentation only and changes no saved state.

| layer | handling |
|---|---|
| product tests | `StableOrderTests.ReflectingPoolsKeepInsertionOrderWithoutASort` pins the insertion order |
| oracle, scenarios, frames | unaffected. Camera centering changes no save, and no compared frame fixture captures a reflecting pool camera cycle |
| persistence | unaffected. The change adds no stored state |

## 82. Healing Showers animates only healed armies the seated player sees (issue 578)

**Original.** `THealingShowersTE.Process` (`GlobalTargetSpells.pas` 2209 to 2220 on current recovery main, the old 2248 to 2258 in the October numbering) creates and places `TImageSequenceAnimation` on every healed army and gates only the sound and watch test on `VisibleForPlayer`. `TAnimation.AnimationControlMode` (`Animation.pas` 159 to 161) includes `amFixedVisible`, so `TAbstractAoWHSMap.UpdateDynamicScene` (`AoWHSMap.PAS` 833 to 860) adds every `DynamicFixedVisibleHS` child to `DynamicVisibleHS` with no exploration or fog check. `TAoWHSMap.DrawDynamicScene` (`AoWHSMap.PAS` 2983 to 2986) calls `inherited DrawDynamicScene` before `DrawFog`, and `TImageSequenceAnimation.Show` (`Animation.pas` 493 to 499) checks only `GetLhx = FAnimationMap.ViewL`. On an explored-but-fogged hex, `TAbstractAoWHSMap.DrawFog` (`AoWHSMap.PAS` 666 to 694) draws the transparent-keyed fog overlay `AoWHSSet.FGeneralImages[1]`, so the healing animation drawn before it shows through the fog and reveals the hidden army's position.

**Port.** The port follows the same draw path (`ImageSequenceAnimation` inherits `FixedVisible` from `Animation.cs`, `GameMap.UpdateDynamicScene` adds `DynamicFixedVisibleHexSprite` unconditionally, `StrategicMap.DrawDynamicScene` runs before `GameMap.DrawFog`, `ImageSequenceAnimation.Show` checks only `HexLevel`, and `GeneralImages[1]` leaves explored fogged terrain visible while `ArmyHexSprite.Show` hides the army). With the emulation switch off, `HealingShowersTokenEvent.Process` gates animation creation and `PlaceHex` on `VisibleForPlayer` alongside the sound check, so a fogged or unexplored hex shows no animation. Both visible and hidden armies still heal, and only presentation changes with no saved state affected. With the switch on (`GateSwitches.EmulateOriginalBugs`), every healed army receives the animation as in the original.

| layer | handling |
|---|---|
| product tests | `PortReview578Tests.HealingShowersAnimatesOnlyVisibleHealedArmies` pins port mode (both armies heal and only the visible hex receives an `ImageSequenceAnimation`). `RecoveryReview576Tests.HealingShowersAnimatesAHealedArmyThatIsNotVisible` pins the original un-gated placement under `GateSwitches.EmulateOriginalBugs` |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so compared runs match the original animation placement |
| persistence | unaffected. The guard adds no stored state |

## 83. A stored count stays inside the domain its byte holds (issue 558)

**Original.** Unit levels, spell levels and city sizes are 1 to 4, and a load refuses a value outside that range (section 62). A hero level is derived from experience and stops at `GetLevelMax`, which is 30 unless a campaign stores a lower `FHeroLevelMax` (`Hero.PAS` 1016 to 1026). `ExperienceToLevel` adds one table row per step and stops when the level reaches that maximum (`Hero.PAS` 1049 to 1060). The table has six rows, indexes 0 to 5 (`Combat.pas` 297). The loop indexes `Level div 5` and leaves the loop before level 30, so the last index it reads is 5.

Each count below is one byte, and every value those caps allow fits that byte.

Production and research store the turn count in a Shortint and decrement it only while it is above zero (`Structur.PAS` 125 to 126 and `Structur.PAS` 813). Zero completes the order. Minus one is the trade sentinel and does not count. A wrapped value from -128 to -2 also stays where it is, because the decrement runs only for a positive count.

A fire stores turns left as a Shortint (`Structur.PAS` 3368 to 3374, the byte write at 3371). `NewTurnDone` decrements a nonzero count and destroys the fire when the count reaches zero (`Structur.PAS` 3593 to 3596). A stored zero is permanent fire. It damages and is not destroyed (`Structur.PAS` 3598). The file byte 255 is the Shortint -1. That value decrements. It is not permanent fire.

Holy ground, unholy ground, a raised mountain and a poison plant store a Shortint and decrement it only while it is above zero. Frozen water decrements until the count is no longer above zero (`Structur.PAS` 4283 to 4304). A flood stores restore days as a Shortint, writes it with fallback -1 (`GlobalEnchantmentSpells.pas` 1241) and decrements until the count is no longer above zero (`GlobalEnchantmentSpells.pas` 1294 to 1295). An enchantment duration is a Shortint, and -1 means permanent. `GetDuration` returns that field as a Byte (`AoWAb.PAS` 933).

Building days are a Byte and decrement until zero (`Structur.PAS` 1483 to 1484). A duration ability is a Byte (`AoWAb.PAS` 10) filled from an Integer total (`AoWAb.PAS` 19). Altar recharge is a Byte that increments until it equals `GetRechargeDays` (`Altar.pas` 223). Sphere picks max is a Byte (`intf_P2_07.inc` 216).

A hero's stored level is a Byte (`intf_P2_07.inc` 42, the byte write at `Hero.PAS` 1650). A city upgrade level is a Byte (`City.pas` 2114). `SetUpgradeLevel` clamps it to the city size and then raises a value below 1 to 1 (`City.pas` 1991 to 1992). Unit upkeep is a Byte (`intf_P2_05.inc` 62). An army stores upkeep in a Byte (`intf_P2_07.inc` 431) and its `GetUpkeep` returns a Byte (`intf_P2_07.inc` 482). A unit resource returns upkeep as a Shortint (`intf_P2_05.inc` 251). City income is written through `SetIncome` of a Byte (`Crops.pas` 296, `City.pas` 1728 to 1735).

**Port.** The game model holds each count as a plain int. The own document keeps the one existing key for that count. No second key is stored. The document version stays 11.

A load of an original file and of an own document refuses a value outside the domain named here. The refusal matches a level outside 1 to 4. A computed value outside its domain is clamped to the nearer end. With `AOW_EMULATE_ORIGINAL_BUGS` on, that write keeps the original truncation, and a step uses the original byte wrap, so an oracle host keeps the original result.

Production turns left and turns total are -1 to 127. Minus one stays the trade sentinel. Fire turns left are 0 to 127. The file byte 255 sign-extends to -1 and is refused, and a stored 0 stays permanent. Holy ground, unholy ground, a raised mountain, a poison plant and an enchantment duration are -1 to 127. Minus one does not step, and a computed duration is clamped. Frozen water days and flood restore days are -128 to 127, the whole signed byte. A step below -128 clamps to -128 and the countdown ends, because the count is no longer above zero. Emulation wraps that step to 127 and the countdown continues. Building days, a duration ability and sphere picks max are 0 to 255, and a computed value above 255 is clamped to 255. Altar recharge is 0 to 10. The persist check and the file rule both read `CountDomain.AltarRechargeMinimum` and `CountDomain.AltarRechargeMaximum`. `RechargeDaysMax` returns that maximum, and a step past the target lands on the target. A hero level is 1 to 30. `SetLevel` and the experience path already stop at `GetLevelMax`. A city upgrade level is 1 to 4 at load, the same cap as a city level, and 1 to the city size on a write.

The level cap bounds the turn totals that come from a unit level, a spell level or a city size. Those inputs are 1 to 4, so the totals fit -1 to 127. A test that needs a larger total overrides the time function and leaves the level inside 1 to 4.

`GetDuration` returns the stored int when the emulation switch is off, and the original byte when it is on. A permanent enchantment of -1 stays -1 on the port path. Hero upgrade event levels stay unsigned bytes. Dispel resistance stays a signed byte.

| layer | handling |
|---|---|
| product tests | `QuantityWrapTests` pins each load refusal, each clamp past the original byte, and a countdown inside the domain that reaches its end. `LevelCapTests` still pins 1 to 4 |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so a computed count still truncates. A shipped file stays inside every domain, and a value outside it is refused at load |
| persistence | The own document stores the same key as before this change. An original file maps the byte as before, and the domain check then refuses a value outside it. No new member exists, so strict export is unchanged |

## 84. Leadership reads the named package bytes (issue 580)

**Original.** `TLeadershipAbility.GetAttack` and `GetDefense` (`AoWAb.PAS` 1216 and 1227) read one byte at `P4LeadershipAttack` and `P4LeadershipDefense` (`Combat.pas` 872 and 873). The shipping package `AoWEPACK.dpl` (image base `0x55700000`) places the attack bytes at VA `0x558E83E7` and the defense bytes at VA `0x558E83EB`. `GetAttack` is at VA `0x557661FC` and `GetDefense` at VA `0x55766210`. Each reader is `mov al, [eax+disp32]` and returns that byte. The nine named bytes from the attack base through the end of defense are 0, 1, 1, 2, 2, 0, 1, 1, 2. Attack level 5 reads 0. Attack levels 6, 7 and 8 read 1, 1 and 2. The next symbol starts at VA `0x558E83F0`. It is a 12-byte-stride table referenced at VA `0x5574CFC4`, and the recovered source does not name it. `GetLevel` returns a byte or 0. Level 0 returns 0 without a read. `AoW.exe` holds neither these tables nor these readers.

**Port.** A level of 0 or below returns 0. `GetLevel` does not return a negative level. A level from 1 through 4 reads that table's entry. With the switch off, a level above 4 uses the last entry of that table, which is 2. With the switch on, a read that lands on one of the nine named bytes returns that byte, so attack level 5 returns 0 and attack levels 6, 7 and 8 return 1, 1 and 2. An attack level of 9 or more, and a defense level of 5 or more, lands past the named bytes. The port does not reproduce that read. It uses the last entry of the table under the switch as well.

| layer | handling |
|---|---|
| product tests | `LeadershipTableTests` reads attack and defense at levels 5 and 9 with the switch off and on, and the named attack bytes at levels 6, 7 and 8 with the switch on. `PublishedCustomMapTests` loads TheRiverlandWars.hsm. That map stores a leadership level past the table, and activation completes |
| oracle, scenarios, frames | emulated for a named byte. A level past the named bytes uses the last entry, which is the same value the switch-off path uses |
| persistence | unaffected. The stored level is unchanged |

## 85. Day 1 rebuilds abilities and then updates the formation (issue 580)

**Original.** `TUnit.NewDay` (`Unit.PAS` 2120) runs when the day becomes 1. It clears the ability count and copies the abilities of the unit resource. That walk happens after `TArmy.Activate` has called `Update`, and `Update` calls `UpdateFormation` (`Army.PAS` 841 and 852). `TArmy.NewDay` (`Army.PAS` 2245) resets the destination, explores and initializes group behavior. It does not call `Update` or `UpdateFormation`. A new game therefore keeps the formation from before the ability rebuild, and external leadership applied by the first update is gone. A loaded game calls `Update` from activation after the abilities are already the stored day-1 set, so the leader bonus is present.

**Port.** After `StartNewMap` returns, each army calls `Update` again. That call is the whole `TArmy.Update` (`Army.PAS` 841). It sorts the units, updates visibility, fog, upkeep, concealment and the independent relation, calls `UpdateFormation`, and raises the update event. The pass runs after every day-1 ability rebuild, including a rebuild that runs later in the same walk than the army that owns the unit. The leader bonus matches a game that was saved and loaded. Under the switch the second call is left out, and a new game keeps the original gap. `TArmy.Activate` adds an army to a player army list only when the army has a player, so an army with no player is not in this pass.

| layer | handling |
|---|---|
| product tests | `DayOneLeadershipTests` takes an army with a leader through `Activate` and the day-1 `NewDay`, with the switch off and on. `PublishedCustomMapTests.OwnFormatSaveRoundTrips` starts each published map and compares the two own-format saves. TheRiverlandWars.hsm showed the leadership chain move to the front on the loaded start and stay there |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so a new game leaves the formation stale as the original does |
| persistence | unaffected. The stored ability data is the data the running game holds |

## 86. An own load keeps equal-priority sprites in stored order (issue 580)

**Original.** `TMapField.AddHS` (`HSEngine.pas` 2092) inserts a sprite before every sprite of equal show priority. A save writes the live list. A later load inserts that list again, so a run of equal priorities reverses. `msComparing` (`HSEngine.pas` 2884) is set only while a comparison load is prepared, and that load appends instead.

**Port.** An own-format load appends each stored hex sprite in document order. The map inside an own campaign save loads the same way since version 13. Before, a campaign held that map as an original image, and its load reversed the runs. The first load of an original map still inserts before equals, so the stack matches the original. Under the switch an own-format load inserts before equals as well.

| layer | handling |
|---|---|
| product tests | `EqualPrioritySpriteOrderTests` saves a field with two equal-priority sprites and loads the own document, the original image, the own document under the switch, and a document written in a known stored order. `PublishedCustomMapTests.OwnFormatSaveRoundTrips` starts each published map and compares the two own-format saves. Athendore.hsm and Coming of the Dread Lord.hsm store several flag messages of one resource on one hex, and the second save keeps that order |
| oracle, scenarios, frames | emulated. The hosts start with the switch, and an original-format load keeps the insert either way |
| persistence | The own document stores the live list. A load of that document keeps the list order |

## 87. A selection with no entry deactivates and one entry is current (issue 592)

**Original.** `TCombatUnitSelectionControl.GetTCUnitHS` returns nil when `FCurrentMove` is -1 (`AoWTC.pas` 2763 to 2768). A Shift click on the only selected unit unselects it, and the sprite unselect clears the whole selection (`AoWTC.pas` 3119 to 3122 and `TCUnitHS.pas` 457 to 463), so the next plain click goes to location selection. A Ctrl click on the only selected unit instead stores -1 as the current move and keeps the mouse capture (`AoWTC.pas` 3127 to 3150). Ctrl toggles the current entry inside a group, and the strategic side allows it only above one army (`Army.PAS` 3873 to 3890). A group of one with no current entry has no group move, and the single-unit branch of `ExecuteMoveSelection` then reads `GetTCUnitHS.FSelectedAbility` from nil (`AoWTC.pas` 3023 to 3028). `CalculateRangedPath` reads the same nil result (`AoWTC.pas` 2887 to 2898), and `TRangedPathHS.Show` reads `FSelection.GetTCUnitHS` while a ranged path is on screen (`AoWTC.pas` 4819 to 4844). On the strategic side a Shift add leaves a group with no current entry (`Army.PAS` 3845 to 3873), destroying one army of a group leaves one survivor with no current entry (`Army.PAS` 3673 to 3683), and `TSelectedArmy.ExecuteMove` reads the move settings at `FCurrentMove` (`Army.PAS` 3904 to 3914). Road building starts with the builder army current (`Army.PAS` 4120 to 4143). A Shift add then keeps the mode with no current army, `TSelectedArmy.ValidateSelection` reads `GetArmyHS.FArmy` (`Army.PAS` 3742 to 3749), and `TSelectedArmy.CalculateMovePath` reads `GetArmyHS.FArmy.FPlayer` in its road block (`Army.PAS` 3751 to 3793). Each nil read faults in the original.

**Port.** `MoveSelector.NormalizeSelection` holds one rule. The list primitives `AddMoveObject`, `DeleteMoveObject`, `DeleteMoves` and `SetCurrentMove` keep the original behavior, and the rule runs once at the end of each operation that changes a selection: a Shift click in either selector, a Ctrl click in the combat selector, a removal for death, flight, possession or army destruction, and `SelectBuildRoad`. A plain click, a rectangle and a current-move change inside a group already end in a right state and get no call. No entry left deactivates the selector and releases the mouse capture, the state before anything was selected. One entry left becomes the current entry, so a Ctrl click on the only selected unit ends with that unit still current and a destroyed group leaves its survivor current and movable. Two or more entries keep the original state, a group with no current entry included, and the selection events of the operations that worked stay the events of the original. `SelectBuildRoad` ends with exactly one entry, the builder army, current, active and captured, from every start, and does not start road mode when it cannot reach that state. In `SelectedArmy` the same rule ends road building when the one current army is not the builder army, and the road test also runs where road mode is used, in `ValidateSelection`, `CalculateMovePath`, `ExecuteMove` and `SetSelection`, because no change of an army's units reaches the selector. Road building never passes to another army and never validates a hex without its owner test. A unit or army that dies or leaves the battle leaves the list at the same moment, by the sprite or the army the entry holds and before the sprite loses its field, through `MoveSelector.RemoveMoveObject` and the army match in `SelectedArmy.OnDestroyArmy` (`Army.PAS` 3673 to 3683). `CalculateRangedPath` keeps its null test for a direct call from outside the selector, and `RangedPathHexSprite.Show` keeps its null test because a group with no current entry reaches it from the combat unit info window. The early returns in `ExecuteMoveSelection`, `SelectedArmy.ExecuteMove` and the owner test skip in `SelectedArmy.ValidateSelection` are gone, because the rule makes their states unreachable. A crash is never emulated, so the emulation switch does not apply to this entry.

| layer | handling |
|---|---|
| product tests | `SelectionNoCurrentUnitTests` drives the real mouse dispatch. A Shift deselect and a plain click that selects the next unit, a Ctrl click on the only unit and a plain click that selects the next unit, a Ctrl click and a Shift deselect and a plain click that selects again, a destroyed group army whose survivor moves on M, a rectangle drag with one, two and three units or armies and a destination click that plots a path, the selection event sequences of the original for a plain click, a Shift add, a Ctrl click, a Shift remove and a rectangle in both selectors, road building from a selected builder army with two destination clicks that give the road order, road building with two armies or another army selected ending with the builder alone current, road building after a Shift add and a destroy, road building ending when a non-builder army becomes current or the builder troop leaves a living army, a ranged path calculation with pre-plotted points and obstacles and no current unit, a ranged path draw with no current unit, the only selected unit dying and a plain click that selects the next unit, and one of two selected units dying with the survivor current |
| oracle, scenarios, frames | unaffected. Selection, capture and road mode are local view state between player inputs. Compared saves, token traces and frames record completed actions only, and none of them holds a selection between inputs |
| persistence | unaffected. The change adds no stored state |

## 88. A throwing map or campaign dispose still clears the slot (issue 607)

**Original.** `THSEngine.LoadHSM` (`HSEngine.pas` 5183) frees `FHSMap` and then calls `SetHSMap(nil)`. That free sits outside the empty `except` that swallows a later load error. `LoadHSMfromStream` (`HSEngine.pas` 5224), `NewHSM` (`HSEngine.pas` 5324) and `THSEngine.CloseHSM` (`HSEngine.pas` 5338) free the map and then clear it, with no `try`/`finally`. `TAoWEngine.CloseHSM` (`Army.PAS` 5895) calls the inherited close and then clears `FGameMap` and `AoWHSMap`. Any exception from that block is replaced with `exception occurred during CloseHSM`. `TAoWEngine.CloseCampaign` (`Army.PAS` 5983) frees `FCampaign` and then assigns nil. `TAoWCombatMap.Destroy` (`AoWTC.pas` 2213) calls the inherited destroy and then assigns `AoWCombatMap` nil. `THSMap.Destroy` (`HSMAP.PAS` 37) triggers the destroy events before that inherited destroy, and `TEObject.Destroy` (`Engine.pas` 2436) is `SetOwner(nil)`, so a raise from the events skips the owner clear and the global clear. `TAoWHSMap.ReleaseCombatMap` (`AoWHSMap.PAS` 2891) frees `FCombatMap` and then assigns nil. `TAoWHSMap.DestroyCombat` (`AoWHSMap.PAS` 2929) frees `FCombat` and then assigns nil. A raise from `Destroy` or `Free` skips the clear, so the half-freed object stays in the field. The next load, close or battle frees that same object again.

**Port.** `DisposeInstalledMap` disposes the installed map and then clears the hex sprite map slot when that slot still holds the map. Both steps run, and the dispose exception still leaves the method. `NewHsm` calls it before it installs the next map, and that dispose exception still leaves the method as the raw exception. `LoadHsm` reads beside the installed map and installs through `InstallReadMap`. A refused file leaves the installed map. `InstallReadMap` closes through `CloseHsm` before it installs the next map. A dispose throw from that close leaves as `InvalidOperationException` with the text `exception occurred during CloseHSM`. `CloseHsm` raises `HexSpriteMapClosing` before the dispose. `SetProgressHandler` assigns the handler field and invokes nothing, so a closing subscriber is the pre-dispose throw. A throw from a closing subscriber leaves the map in the slot, because the player retries the close. A throw from dispose clears the slot when it still holds that map and is still reported as `InvalidOperationException` with the text `exception occurred during CloseHSM` and with no inner exception. `GameMap.Dispose` runs every step and detaches the owner last. `CombatMap.Dispose` runs every step. It clears `GameEngine.CombatMap` only when that slot holds this map. A throw from `MapDestroying` or from the effects loop still clears the owner and that slot when it holds this map, so the engine does not dispose that map again. A dispose of an older combat map leaves a newer map in both pointers. `ReleaseCombatMap` runs the destroyed event, the dispose, the field clear and the seated-player reset, in that order. The field is cleared when it still holds this map. `DestroyCombat` runs deactivate, finalize, the turn-log branch, the dispose and the field clear, in that order. The field is cleared when it still holds this battle. A throw from the destroyed event, from deactivate or from finalize still runs the later steps, and the first exception leaves the method. `DestroyCombat` also takes the game-over lock and drops it in a later step, before the battle dispose. `ArmyCombatMoveTokenEvent` and the fast path of `ExplorationSite` take that lock across `DestroyCombat` and drop it by disposing the holder, so a throw from `DestroyCombat` still leaves the count at zero. The stored game-over events flush when the count reaches zero. A flush that throws while another exception is in flight is logged and that exception continues. A flush that throws on its own leaves. The next defeat is delivered. `TeardownSequence` logs each later exception with the step name. The hot-seat branch of an army battle takes the AI executor lock and the game-over lock and sets the combat mode to restoring before the user event, where `MoveT.PAS` 2939 does those three after the trigger, so a callback that runs at once leaves the mode at moving and the move continues. `TacticalBattle.Finalize` still runs the base finalize after the map release, so the executing flag is cleared, and the first exception leaves that method. The next battle starts. `CloseCampaign` disposes the campaign and then clears `Campaign` when the slot still holds that campaign. The dispose exception still leaves the method. `NewCampaign` creates the campaign with a null owner, so a campaign is never an engine child. There is no emulation switch. The port reads a map beside the installed one and closes the previous map through `CloseHsm` at install.

| layer | handling |
|---|---|
| product tests | `MapSlotTeardownTests` covers `LoadHsm`, `InstallReadMap`, `NewHsm`, `CloseHsm`, `CloseCampaign`, `ReleaseCombatMap` and `DestroyCombat`. A dispose that throws once leaves the hex slot, the combat slot and the owner empty. `NewHsm`, `CloseHsm` and the combat paths report the same exception as before. `LoadHsm` and `InstallReadMap` report `exception occurred during CloseHSM` when the previous map's dispose throws. The next load installs a new map. After `ReleaseCombatMap` the next `InitializeCombatMap` loads a battle map, and after `DestroyCombat` the next `CreateCombat` installs a battle. A one-shot throw from `CombatMapDestroyed` and a one-shot throw from a combat object in `Deactivate` each leave the field clear, and the next battle starts. Disposing an older combat map leaves the newer map in `GameEngine.CombatMap`. A throw from `DestroyCombat` in an army battle and in a site search leaves the game-over lock count at zero, and the player who then loses is out of the game. A second failing step of `ReleaseCombatMap` is logged with the step name. A hot-seat callback that runs twice releases the game-over lock and the AI executor lock once |
| oracle, scenarios, frames | unaffected. A compared run does not throw from map or campaign dispose |
| persistence | unaffected. No stored field changes |

## 89. Wall target rows keep the opponent cpu id (issue 513)

**Original.** `TCombatPredictorUnit.UpdateWallTargets` stores cpu id 0 in every cached row (`CombatPredictor.pas` 119 and 138). The stale-row scan and the fill loop then disagree with the plain target cache. With an opponent whose id is 0, stale rows stay and every other opponent is appended again. Without that opponent, every row is removed and recomputed on every update. Duplicates reach `RoundTargets` and `IncomingCombatValue`.

**Port.** With `GateSwitches.EmulateOriginalBugs` off, both wall-row construction paths store `u.CpuId`, as `UpdateTargets` already does. A repeated update keeps one row per opponent and adds no work. With the switch on, the rows store 0 and the original scan, duplication and work counts remain.

| layer | handling |
|---|---|
| product tests | `CombatEstimateCacheTests.WallTargetRowsKeepTheirOpponentIdsAndDoNotDuplicate` covers an opponent with id 0 under both switch states. `PredictorStaleTargetTests.TheWallScanKeepsRowsOrRebuildsThemUnderEmulation` covers the rebuild without opponent 0 |
| oracle, scenarios, frames | emulated. The hosts set the switch for comparison with native results, so these runs exercise the original cache behavior |
| persistence | unaffected. Predictor caches are runtime state |

## 90. Deleting a combat target returns its incoming wall value (issue 513)

**Original.** `TCombatObject.AddTarget` adds wall combat value to `Target.FIncomingWallCombatValue`, but `DeleteTarget` subtracts only ordinary incoming combat value (`Combat.pas` 5479 and 5506). Dead, fled and side-changing attackers leave their wall value on defenders. `TCombatWall.GetTargetPriority` reads the leaked total.

**Port.** With the switch off, `CombatObject.DeleteTarget` subtracts the reverse row's `WallCombatValue` before removing that row. The incoming total then equals the sum of `TargetedBy` after every add and delete. With the switch on, the subtraction is left out as in the original.

| layer | handling |
|---|---|
| product tests | `CombatEstimateCacheTests.DeleteTargetReturnsItsIncomingWallValue` and `CombatObjectCachesEqualARebuildAfterAddsDeletesSideMovesAndDamage` check the totals and reverse rows |
| oracle, scenarios, frames | emulated. Compared runs keep the original leaked total |
| persistence | unaffected. Target caches are rebuilt at runtime |

## 91. Predictor efficiency counts lost hit points (issue 514)

**Original.** A surviving damaged unit adds `Round(ObtainValue * HitPoints / (InitialHitPoints * 2))` to its side's loss (`CombatPredictor.pas` 886 and 887). `HitPoints` is the amount left, so a nearly dead survivor contributes less loss than a slightly damaged one.

**Port.** With the switch off, the loss numerator is `ObtainValue * (InitialHitPoints - HitPoints)`. With the switch on, the original integer multiplication and real division remain unchanged.

`InitialHitPoints` comes from a signed-byte hit-point count times 100. A surviving damaged unit has positive hit points below that initial value, so the subtraction is nonnegative and bounded by `InitialHitPoints`. The corrected path converts the obtain value and the initial hit points to `double` before multiplication. Its numerator and denominator therefore have no 32-bit integer multiply. The rounded term has magnitude at most half the obtain value and fits `int`, including every stored obtain value. The existing accumulation of side losses is unchanged.

| layer | handling |
|---|---|
| product tests | `CombatEstimateCacheTests.EfficiencyCountsHitPointsLostRatherThanLeft` gives 55 under emulation and 500 with the correction for the same survivors |
| oracle, scenarios, frames | emulated. Native comparisons retain the original loss term |
| persistence | unaffected. Efficiency is a runtime cache |

## 92. Target priority leaves the target-strength cache alone (issue 514)

**Original.** `TCombatObject.GetTargetPriority` and `TFastBattleUnit.GetTargetPriority` store priority divided by the attacker count in `FTargetStrength` (`Combat.pas` 5548 to 5552 and `AIGroup.pas` 6973 and 6993). They do not set the strength-invalid flag. A strength read before a priority read therefore changes every later strength read until the next target change. Safety and flee estimates depend on call order.

**Port.** With the switch off, neither priority implementation writes `TargetStrength`. The ordinary and fast-battle priority formulas are unchanged, so this correction adds no arithmetic. With the switch on, both write normalized priority into the strength cache as the original does.

| layer | handling |
|---|---|
| product tests | `CombatEstimateCacheTests.BaseTargetPriorityDoesNotOverwriteTargetStrength` covers the base method. `TargetPriorityDoesNotOverwriteTargetStrength` covers the fast-battle override and its `CombatUnit` strength reader |
| oracle, scenarios, frames | emulated. Compared runs keep the original call-order dependence |
| persistence | unaffected. These are runtime caches |

## 93. Defender melee estimates use defender damage types (issue 514)

**Original.** `TMeleeRound.CalculateUnitStrikes` and `CalculateStrikes` evaluate both sides with `FAttackerDamageTypes` (`AoWAb.PAS` 1575 to 1579 and 1686 to 1690). A defender's retaliation estimate therefore uses the wrong immunities and protections. The real defensive strike already uses `FDefenderDamageTypes`.

**Port.** With the switch off, each loop selects `_defenderDamageTypes` for a defender-side strike and `AttackerDamageTypes` otherwise. With the switch on, both loops use the attacker's types for every strike. Only type selection changes, so the damage arithmetic and its bounds are unchanged.

| layer | handling |
|---|---|
| product tests | `CombatEstimateCacheTests.DefenderStrikesUseTheDefendersDamageTypes` covers troop and combat-object entry points. A fire-and-physical attacker with physical immunity against a physical defender produces a positive emulated estimate and zero corrected estimate |
| oracle, scenarios, frames | emulated. Compared runs keep the original estimate |
| persistence | unaffected. Melee rounds are runtime estimates |

## 94. Predictor work is charged once (issue 514)

**Original.** `TCombatPredictor.Execute` charges `FWork * 58` but never resets `FWork` (`CombatPredictor.pas` 461). Every later execution charges all earlier target evaluations again and consumes more of the AI time slice.

**Port.** With the switch off, `Execute` captures the current work and resets `Work` before charging the captured value. The next execution charges only work done since that point, including zero for a fully cached repeated execution. With the switch on, the lifetime total is charged every time. The multiplication by 58 is unchanged, and `Work` remains a count of target evaluations accumulated between charges.

| layer | handling |
|---|---|
| product tests | `CombatEstimateCacheTests.ExecuteChargesOnlyWorkDoneSinceThePreviousCharge` records charges 116 and 0 with the correction and 116 twice under emulation |
| oracle, scenarios, frames | emulated. Compared runs retain the original process-time charges |
| persistence | unaffected. Work and process time are runtime counters |

## 95. Deleting a predictor unit subtracts its side strength (issue 513 cache audit)

**Original.** `TCombatPredictor.DeleteUnit` adds the deleted unit's strength to every damage-type total (`CombatPredictor.pas` 479 to 481). The side totals then count that unit twice rather than removing it. This is the same asymmetric running-total class as section 90, found during the requested cache audit.

**Port.** With the switch off, deletion subtracts each strength value that `AddUnit` added, and it reads strength only for a troop that is neither disposed nor retired. After pruning departed units, the predictor clears and rebuilds the affected side total from the remaining live troops, so no disposed troop is read. With the switch on, deletion adds the value and pruning leaves the old total as in the original. The strength arithmetic and its operands are unchanged apart from the sign of the same loaded value.

| layer | handling |
|---|---|
| product tests | `CombatEstimateCacheTests.DeleteUnitSubtractsItsSideStrength` checks the remaining side total under both switch states. `PredictorCachesEqualARebuildAfterAddsDeletesAndRepeatedSetup` compares every damage-type total with a rebuild |
| oracle, scenarios, frames | emulated. Compared runs retain the original addition |
| persistence | unaffected. Predictor side strengths are runtime caches |

## 96. Showing a panel clears its hidden mark (issue 533)

**Original.** `TAOWPanel.SetVisible` sets `FHidden` when it shows a panel (`AoWPanel.pas` 191 to 211). The next draw treats the panel as though it had just been hidden.

**Port.** A shown panel clears `IsHidden`. With the switch on, it keeps the original assignment and marks the panel hidden.

| layer | handling |
|---|---|
| product tests | `ControlsReview533Tests.ShowingAPanelClearsItsHiddenMark` pins both switch states (deviations.md section 96) |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so the compared draw keeps the original hidden mark |
| persistence | unaffected. Panel visibility is not saved state |

## 97. Moved masked windows invalidate strips at the frame edges (issue 533)

**Original.** `TAOWWinManager.DrawSurface` starts the right strip of a window that moved left at `FWinLeft + FFrameRight`. The top strip of a horizontal move ends at `FBackRect.Top + FFrameBottom` (`AOWWinManager.pas` 276 to 325).

**Port.** The right strip starts at the right edge of the new right frame. The top strip uses the top frame height. With the switch on, both original edges remain.

| layer | handling |
|---|---|
| product tests | `ControlsReview533Tests.MovedMaskedWindowUsesTheNewRightFrameAndTheOldTopFrame` pins both switch states (deviations.md section 97) |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so the compared dirty rectangles use the original edges |
| persistence | unaffected. Dirty rectangles are not saved state |

## 98. The peace answer counts gold and mana escrow (issue 524)

**Original.** `OfferPeace.AnswerAI` adds `EscrowGold` twice in the outnumbered peace answer (`Diplomacy.pas` 758). The sibling war declaration adds gold and mana. The port copied the doubled gold term.

**Port.** With the emulation switch off, the peace answer compares the random threshold with `EscrowGold + EscrowMana`. With the switch on, it keeps the doubled gold term. A mana-only offer can therefore be accepted in port mode and is rejected in emulation.

| layer | handling |
|---|---|
| product tests | `SessionOriginalBug524Tests.PeaceAnswerCountsEscrowMana` pins both switch states (deviations.md section 98) |
| oracle, scenarios, frames | emulated. AI diplomacy keeps the original threshold |
| persistence | unaffected. The escrow members are unchanged |

## 99. A failed save restores the turn timer (issue 524)

**Original.** `SaveGameTokenEvent.Execute` enables the turn timer only after a successful save (`MoveT.PAS` 1866 to 1881). An exception leaves it disabled.

**Port.** The enable call runs in `finally`, after both a successful save and a caught failure. No emulation branch exists because a failed save is outside the compared runs and the successful path is unchanged.

| layer | handling |
|---|---|
| product tests | `SessionOriginalBug524Tests.FailedSaveRestoresTheTurnTimer` refuses the write and reads the restored timer (deviations.md section 99) |
| oracle, scenarios, frames | unaffected. They do not inject a save failure |
| persistence | unaffected. The save bytes and failure handling are unchanged |

## 100. Incoming e-mail validates and releases both preview maps (issue 524)

**Original.** `EmailGameControl.ValidateIncomingGame` checks the previous map's current player against the new map's player count (`Diplomacy.pas` 2606 to 2614). A current player outside the previous map's own count reads past that list.

**Port.** The guard reads `previousMap.Players.Count`. Both previews are disposed in nested `finally` blocks, so a failure while disposing one still releases the other. The earlier port left both previews undisposed on the refusal path. No emulation branch exists because emulation never reproduces the invalid read or the leak. A rejected overwrite takes the next unused file name instead of disappearing into the exception log.

| layer | handling |
|---|---|
| product tests | `SessionReview524Tests.IncomingEmailChecksThePreviousMapsOwnPlayerCountAndDisposesBothMaps` uses a previous map with fewer players and counts both disposals (deviations.md section 100) |
| oracle, scenarios, frames | unaffected. They do not receive PBEM turns |
| persistence | unaffected. Only preview reads and the destination choice change |

## 101. Day-1 hero counts exclude the detached leader (issue 524)

**Original.** Day 1 leaves the detached leader in `Player.Heroes`, as section 64 records. `UpdateHeroJoin` starts the first offer when that list holds one hero. `HeroCountMax` is compared with the same count, `TurnInfo.Heroes` stores it, and `GetAverageHeroCount` averages it. Continuous play therefore counts one hero too many on a custom map without fixed leaders.

**Port.** Section 64's emulation-gated removal also corrects those consumers in port mode. The first-offer rule asks for no hero beside the leader in port mode and for one hero under emulation. Section 170 has the case of the campaign, where the leader stays in the list. The cap comparison, turn statistics, and average read the resulting list without another special case.

| layer | handling |
|---|---|
| product tests | `Day1LeaderRemovalTests.HeroConsumersUseTheCorrectedDay1Membership` pins the statistics, average, and cap comparison. `FirstHeroOfferUsesTheEmptyPortHeroList` and `FirstHeroOfferKeepsTheOriginalCountUnderEmulation` pin both first-offer rules (deviations.md section 101) |
| oracle, scenarios, frames | emulated. Day-1 membership and the first-offer condition match the original |
| persistence | unaffected. `Player.Heroes` remains runtime membership, with own-format membership covered by section 70 |

## 102. The PBEM end-turn fallback uses its player argument (issue 524)

**Original.** The non-playing or non-human arm of `PbemPlayerControl.EndTurn` calls the base method with the current player instead of the method's `player` argument.

**Port.** The fallback passes `player`, matching the playing-human arm and the base contract. No emulation branch exists because compared runs do not drive a PBEM hand-over.

| layer | handling |
|---|---|
| product tests | `SessionOriginalBug524Tests.PbemEndTurnUsesItsPlayerArgumentOutsideThePlayingHumanArm` separates the current and passed players and reads the passed player's end-turn state (deviations.md section 102) |
| oracle, scenarios, frames | unaffected. They do not run PBEM hand-over |
| persistence | unaffected for compared saves. The correct player receives the turn notices in PBEM play |

## 103. A campaign exit chooses its save once (issues 524 and 714)

**Original.** `ExitGame` and `SaveGameOnExitCallBack` (`PlayerC.PAS` 326 and 388) both test the extension of the strategic map. A campaign whose file name is set and whose map is not `.csm` saves that campaign file directly, and the question names it. A map of `.csm`, or a campaign with an empty file name, asks for a name. The direct save writes `Campaign.FileName` as it stands, and that name can be the campaign definition.

**Port.** The question and the callback share one decision, stored before the question. A direct save is a campaign save (`.acg` or `.oacg`) that is not an external path. A definition (`.cam` or `.ocam`) asks for a name, and nothing is written over that file or beside it until the player names a save. An original `.acg` is written as the own sibling and the original file stays. A waiting save event receives the chosen name before any campaign write, so the callback writes that file and then leaves. A failed write warns and stays. Cancel stays. Answering No leaves without a write. A waiting exit is one value: the mode, the callback and the save choice. The callback can be null, and that exit still waits. Taking the value out clears it in one step. A window close replaces a waiting exit. The earlier callback runs once with false. The value is clear before that call, and the close is stored. The open question stays on the screen, and Yes saves and then runs the close. A second Exit or a second Load is refused. The refused request runs once with false, and the waiting exit stays. The first answer runs once. The original called the waiting callback with false and left it set. On a network game the same rule applies while the multiplayer question is open. A close keeps that question. A second Exit or Load is refused. The original replaced the callback and asked again. An e-mail exit stores the continuation and runs it once. A good write runs it with true. A refusal or a cancel runs it with false. There is no emulation branch. This is an exit dialog outside compared runs.

| layer | handling |
|---|---|
| product tests | `SessionOriginalBug524Tests.CampaignExitSaveChecksTheCampaignFileNameAtBothDecisions` goes through the question, the save window and the next frame, and reads the written file and the exit. `Issue714ExitSaveTests` reads a definition that asks, a name chosen in the save window, and the own sibling of an original `.acg`. `Issue714SaveEventCallerTests` reads success, a refused write and cancel for the e-mail turn and for a lost connection. A lost connection leaves on cancel. `Issue714Fold1Tests` reads a refused second exit, a close that saves and then closes, an e-mail load that opens the chosen game, and an e-mail quit. `Issue714Fold1WindowTests` reads that close and that quit through `MainForm.CloseRequested`. It also reads a menu exit and then a window close, in a local game and in an e-mail game. One question stays, and Yes saves once and closes |
| oracle, scenarios, frames | unaffected. They do not drive the exit dialog |
| persistence | unaffected. A direct save still writes the campaign save the decision named. A definition is not a save file |

## 104. Canceling a connection save exits once (issue 524)

**Original.** `PlayerConnectionEventLog.ExitSaveGameCallback` calls `ExecuteExitGame` in the empty-file arm and again after the conditional (`PlayerC.PAS` 1703 to 1711).

**Port.** The empty-file arm does nothing, and the single trailing exit runs for cancel and for a successful save. No emulation branch exists because the duplicate UI exit is outside compared runs.

| layer | handling |
|---|---|
| product tests | `SessionOriginalBug524Tests.CancelingAConnectionSaveExitsOnce` counts one exit (deviations.md section 104) |
| oracle, scenarios, frames | unaffected. They do not open the connection-loss dialog |
| persistence | unaffected. No save is written on cancel |

## 105. Unassigned leader skill points fail validation (issue 524)

**Original.** `Player.Validate` adds the unassigned-skill-point diagnostic but leaves its result true (`Player.PAS` 536 to 542). The sphere and placement diagnostics return false.

**Port.** With the emulation switch off, the skill-point diagnostic also returns false. With the switch on, validation keeps the original success result after logging the diagnostic.

| layer | handling |
|---|---|
| product tests | `SessionOriginalBug524Tests.UnassignedLeaderSkillPointsFailMapValidation` pins both switch states and the diagnostic (deviations.md section 105) |
| oracle, scenarios, frames | emulated. A compared map with unassigned points keeps the original acceptance |
| persistence | qualified. Port mode refuses a map with unassigned leader skill points, while emulation accepts it |

## 106. A duplicate empty player name gets a suffix (issue 524)

**Original.** `SetupControl.ValidatePlayerName` reads the last character of a duplicate name without checking its length (`AoWSetup.pas` 986 to 990). Two empty names fault.

**Port.** An empty name takes the no-digit arm and becomes `2`. A duplicate nonempty name without a trailing digit from 1 to 8 gains that same shipped suffix. No emulation branch exists because emulation never reproduces a crash.

| layer | handling |
|---|---|
| product tests | `SessionReview524Tests.DuplicateEmptyPlayerNameGetsANumericSuffix` validates the second empty name, a duplicate `Bob`, and a duplicate `Ann8` (deviations.md section 106) |
| oracle, scenarios, frames | unaffected. They do not join a setup session with an empty name |
| persistence | A duplicate nonempty name without a trailing digit from 1 to 8 is stored with the shipped suffix `2` |

## 107. A rejected setup preview is disposed (issue 524)

**Original.** `SetupControl.PickMap` frees a preview only on the accept arm (`AoWSetup.pas` 1209 to 1215). An e-mail map or a map rejected by another host rule stays allocated.

**Port.** A `finally` disposes the preview on accept, reject, and exception paths. No emulation branch exists because only resource lifetime changes.

| layer | handling |
|---|---|
| product tests | `SessionReview524Tests.RejectedPreviewMapIsDisposed` rejects an e-mail map and counts its destruction (deviations.md section 107) |
| oracle, scenarios, frames | unaffected. Preview content and acceptance are unchanged |
| persistence | unaffected. No file changes |

## 108. Multi-move validation combines every event (issue 524)

**Original.** `MultiMoveTokenEvent.Execute` overwrites `valid` while walking events down to index 0 (`MoveT.PAS` 3317 to 3326). The first event alone decides the reported result and whether the moves execute.

**Port.** With the emulation switch off, a conditional expression combines the current value with each `events[i].Validate()` call, so every event runs its validation and any invalid event rejects the multi-move. With the switch on, the assignment keeps only the first event's result.

| layer | handling |
|---|---|
| product tests | `SessionReview524Tests.MultiMoveCombinesEveryValidation` places a valid event before an invalid one and pins both switch states (deviations.md section 108) |
| oracle, scenarios, frames | emulated. Multi-move execution and validation reports keep the original result |
| persistence | unaffected. The event list is unchanged |

## 109. Campaign-transfer preview failure releases the map (issue 524)

**Original.** `CampaignTransferSettings.SetupSelection` frees its preview after the transfer values are read (`Diplomacy.pas` 2044). An exception during those reads leaves the preview allocated. `SetupControl.PickMap` has the same gap on its accept path beside the rejected-preview leak in section 107.

**Port.** Both methods dispose their previews in `finally`, covering refusal, success, and exception paths. No emulation branch exists because only resource lifetime changes.

| layer | handling |
|---|---|
| product tests | `SessionReview524Tests.CampaignTransferFailureDisposesThePreview` throws after a successful preview read and counts its destruction. `RejectedPreviewMapIsDisposed` covers the PickMap refusal arm (deviations.md section 109) |
| oracle, scenarios, frames | unaffected. Preview content and successful transfer values are unchanged |
| persistence | unaffected. No file changes |

## 110. A refused negotiation move cancels the answer's effects (issue 524)

**Original.** `NegotiateTokenEvent.Accept` and `Reject` pass the result of `CreateArmyMoveTokenEvent` to the executor without a nil check (`Diplomacy.pas` 216 to 220 and 238 to 242). A stored move cost above the army's current points passes `Validate`, which has no move-point comparison, but the factory returns null. Accept has already deducted the gold when the null is inserted. Reject inserts the null attack on the same path. The army target also transfers before Accept discovers that the current payer balance is below the offered gold.

**Port.** `NegotiateTokenEvent.Execute` checks the current payer balance and creates the required move before it asks the field or target. A failed check reports validation failure and ends the token without asking the target, so there is no transfer, gold payment, success message, or queued move. The target handlers keep their target-specific pledge checks. Accept and Reject use the prepared move, and a direct call outside Execute keeps guarded gold and factory fallbacks. The token keeps each prepared move until it gives it to the executor. After every other end the move never runs. The next check of the token drops it. `Validate` keeps the original checks and does not compare stored and current move points. No emulation branch exists because emulation never reproduces a crash.

| layer | handling |
|---|---|
| product tests | `NegotiationAndSetupTests.AcceptWithStoredCostAboveCurrentPointsTakesNoGoldAndQueuesNoMove` and `RejectWithStoredCostAboveCurrentPointsQueuesNoAttackAndDoesNotThrow` cover the token boundary. `NegotiateTransactionTests` drives an independent army and a city with its garrison through accept and reject with too few move points and accept with too little current gold. It checks owners, gold, mana, unit counts, messages, and queued events, and proves the target is not asked. The successful army accept pays once and executes the prepared combine. `AcceptWithoutPaymentDropsThePreparedMove`, `TargetWithoutAnAnswerDropsThePreparedMove` and `AcceptHandsThePreparedMoveToTheExecutor` cover the end of the prepared move |
| oracle, scenarios, frames | unaffected. They do not inject move-point loss or gold loss between a queued negotiation and its answer |
| persistence | unaffected. Stored move points and the negotiation token keep their existing fields |

## 111. Transfer and leader setup close their brackets on failure (issue 524)

**Original.** `CampaignTransferSettings.ExecuteSelection` ends its synchronized bracket only after all transfer work. An exception leaves the map synchronized, which changes later random calls. `SetupControl.SetupMap` clears `Leader.UpdateFromLibrary` only after `Leader.Assign`, so an exception leaves hero persistence in the updating mode.

**Port.** `ExecuteSelection` calls `SynchronizeEnd` in `finally`. `SetupMap` calls `UpdateFromLibraryEnd` in `finally`. No emulation branch exists because compared runs do not inject these failures and successful behavior is unchanged.

| layer | handling |
|---|---|
| product tests | `NegotiationAndSetupTests.TransferFailureClosesTheSynchronizedBracket` throws with no leader and reads a clear synchronized state. `LeaderAssignFailureClearsUpdatingFromLibrary` throws from Assign and reads a clear UpdatingFromLibrary flag (deviations.md section 111) |
| oracle, scenarios, frames | unaffected. No failure is injected |
| persistence | unaffected. Successful transfer state and leader assignment are unchanged |

## 112. Preview teardown and layout retries finish every pending step (issue 524)

**Original.** The port's e-mail preview cleanup ran two disposals in one `finally`, so a throwing first dispose skipped the second. `LayoutSession.Resolve` consumed fixups as soon as a module registered, and a later failure discarded the module without restoring those fixups. A replacement module missed the assignments and other components could retain references to the disposed tree.

**Port.** E-mail preview disposal nests the two `finally` blocks, so both maps are released even when the first dispose throws. `LayoutSession` retains applied fixups by module and requeues them when that module fails. A replacement applies them again, and an unreplaced failure leaves them pending instead of silently succeeding with stale references. No emulation branch exists because these are port-only failure paths.

| layer | handling |
|---|---|
| product tests | `SessionReview524Tests.PreviousPreviewDisposeFailureStillReleasesTheIncomingPreview` throws from the previous map teardown and counts both releases. `LayoutSessionTests.FailureAfterResolveForgetsTheModuleAndAllowsTheSameNameAgain` also proves that the replacement receives the consumed fixup (deviations.md section 112) |
| oracle, scenarios, frames | unaffected. Normal preview and layout behavior is unchanged |
| persistence | unaffected. No stored state changes |

## 113. Diplomatic tokens act only while the action is unanswered (issue 524)

**Original.** `DiplomaticAction.CanAccept` and `CanReject` always return true, and `CanSend` checks only resources and the proposal. A duplicate token can accept or reject an answered action, move a settled log through a null reference, or deduct resources for a second send while the first offer remains unanswered.

**Port.** Accept and reject require `Reaction == None`. Send also requires that state and no earlier successful send, held in a runtime flag. A duplicate token finishes without another resource deduction, relation change, or log move. The flag is not persisted. This is a transaction guard, not an emulation branch.

| layer | handling |
|---|---|
| product tests | `SessionOriginalBug524Tests.SettledDiplomaticActionCannotBeAcceptedOrRejectedAgain` rejects a second answer. `DuplicateDiplomaticSendDoesNotChargeEscrowTwice` sends once, proves the second CanSend is false, and keeps gold and mana unchanged (deviations.md section 113) |
| oracle, scenarios, frames | unaffected. Normal first-send behavior is unchanged |
| persistence | unaffected. Reaction and the runtime sent flag supply the guard, and no field is added to stored state |

## 114. A failed song advances within one playlist round (issue 529)

**Original.** `TSongPlayer.Play` and `PlayEx` leave `spPlaying` set when the backend rejects a song. `Update` advances on the next tick and retries song 0 after the last song (`Sound.pas:909-967`). An early port addition cleared `spPlaying` and retried only after a list change. It also restarted song 0 after an explicit stop when the list changed.

**Port.** A direct play or an update tries each song at most once in list order, wrapping at the end. A failure skips to the next song. A success starts that song. One full round of failures clears `spPlaying`, and later updates do not retry. A list change that removes the playing song also spends one full round through `Play(0)`. A list change after an explicit stop leaves playback stopped. This avoids both the original's retry of one corrupt song on every tick and the early port's silent stall.

Restoring a saved song seeks its order but does not restore a tempo change made inside that order or its row position. libopenmpt derives tempo from the pattern and exports current speed only for reading. The saved `Speed` value remains for diagnosis. This is a small known difference after a load.

| layer | handling |
|---|---|
| product tests | `SongRetryTests.AFailedSongSkipsToTheNextSong`, `OneFullFailedRoundStopsWithoutRetryingOnUpdate`, and `AListChangeAfterStopDoesNotRestartAStoredFailure` pin this section, 114 |
| audio | the playlist uses fake backends and no audio device. Real module rendering is unchanged |
| oracle, scenarios, frames, persistence | unaffected. Song failure handling changes no saved state or presented image |

## 115. The Sfx volume getter uses the 0 to 127 master scale (issue 529)

**Original.** `TGalaxySoundSystem.GetSFXVolume` divides Galaxy's 0 to 127 sample master by 32767 and rounds (`GalSndS.pas:458-466`). Every nonnegative setting therefore reads 0.

**Port.** `SdlSoundSystem.GetSfxVolume` divides by 127, the inverse of the setters' scale. Settings of 0, 50, and 100 read back 0, 50, and 100. The original has no reader of this getter, and no compared save, trace, or frame depends on it, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `PlatformAudioTests.SfxVolumeRoundTripsThroughGalaxyMasterScale` pins this section, 115 |
| audio | `GalaxyChecks` checks the corrected getter with a memory mixer and no audible output |
| oracle, scenarios, frames, persistence | unaffected. The getter has no game reader and changes no saved state or presented image |

## 116. Save names keep dots before a final save extension (issue 531)

**Original.** The save dialog and the exit-save default cut a name at its first dot (`AoWFileDialog.pas:362-363` and `:477-481`, `PlayerC.PAS:326`). A stored name such as `Mountain Clash.hsgn.asg` becomes `Mountain Clash.asg`.

**Port.** With `GateSwitches.EmulateOriginalBugs` off, a file-derived default loses exactly one final file ending, whatever that ending is. A typed name or a title inside the map keeps every other dot. The save-name path-part validation still applies. With the switch on, that one method returns the original prefix before the first dot for typed, remembered and exit-save names.

| layer | handling |
|---|---|
| product tests | `FileDialogRegressionTests.SaveNamesFollowTheOriginalBugSwitch` pins both switch states. `FileNamesLoseExactlyOneLastEnding` covers a file-derived default. `MapTitlesKeepTheirDots` covers a title inside the map (deviations.md section 116) |
| oracle, scenarios, frames | emulated. Dialog text and written names keep the original first-dot truncation |
| persistence | qualified. Port mode removes one file ending from file-derived names and preserves dots in typed names and map titles. Emulation truncates at the first dot as the original does |

## 117. The wizard tower price ends with a full stop (issue 631)

**Original.** `WizardsTowerDialog.ShowTower` ends the gold price with a comma (`AoW.exe`, `ShowTower`). The comma is a slip. A full stop is the mark this sentence takes.

**Port.** The price ends with a full stop. With `GateSwitches.EmulateOriginalBugs` the price ends with the shipped comma.

| layer | handling |
|---|---|
| product tests | `OriginalDialogBugTests.WizardTowerPricesFollowTheOriginalOnlyUnderEmulation` pins both switch states (deviations.md section 117) |
| oracle, scenarios, frames | unaffected. No expectation records this label |
| persistence | unaffected. The price is a label and is not stored |

## 118. The intro film plays at the music volume (issue 49)

**Original.** `TIntroScene.InitializeSound` releases the sound system and plays the film through a DirectSound buffer of its own (`AoWIntroScene.pas` 42 to 75). It creates the buffer without volume control and never sets a volume, so a player who turned the music down or off still hears the film at full volume.

**Port.** The film's sound is a stream in the mixer (`SoundStream`) with the gain of the music. A change of the music volume takes effect with the next block of 50 ms while the film plays. The film is silent when the music is off or its volume is 0, and it keeps its time. The effects volume has no part in it (owner, 2026-12-23).

| layer | handling |
|---|---|
| product tests | `SoundStreamTests.TheStreamFollowsTheMusicVolumeWhileItPlays` changes the volume and the music switch between blocks and checks the output and the position |
| oracle, scenarios, frames | unaffected. No compared run plays the film, and none compares sound, so the switch `AOW_EMULATE_ORIGINAL_BUGS` has no part in it |
| persistence | unaffected. The film stores nothing |

## 119. A bridge at the edge of the map connects (issue 521)

**Original.** `THexagonBridge.Connect` and `Disconnect` (`HxBridge.pas` 117 and 135) step their walk over the six neighbours inside the bounds test, so a neighbour off the map holds the walk for ever. `UpdateExclusiveMoves` (`HxBridge.pas` 246) reads the terrain of its neighbours with no bounds test. `DirectionValid` accepts a bridge that leads north to south in column 0, so a bridge can stand there. The map editor of the original lays a border six hexes wide around every level (`TAoWHSMap.InitializeMapLevel`, `AoWHSMap.PAS` 2261), and no piece stands on the border, so its own maps never meet the case.

**Port.** `HexBridge.Connect` and `Disconnect` step the walk after the test, and a neighbour off the map is no side of the bridge. There is no emulation switch, because the original computes no result here.

| layer | handling |
|---|---|
| product tests | `OriginalBugs521Tests.ABridgeOnTheEdgeOfTheMapConnectsAndDisconnects` places a bridge in column 0 and fails after a bound of 20 seconds without the fix |
| oracle, scenarios, frames | unaffected. The border keeps a bridge off the edge of a compared map |
| persistence | unaffected. No stored field changes |

## 120. A cave that leads nowhere is no way (issue 521)

**Original.** `TCave.MoveExclusive` (`Cave.pas` 214) reads the terrain of its destination when the entrance is idle and there is no destination. The other members of the cave (`Destroy`, `EnterMovePoints`, `CanEnterSelection` and `ArmyPlaced`) step one level up or down with no bounds test, so an upward cave on level 0 (section 121) reads level -1.

**Port.** `Cave.DestinationLevel` gives the level an entrance leads to, or null for an idle entrance and for one that leads off the map. Without a destination the cave offers no move, no unit enters, the enter cost is -1, and an army on it explores nothing. There is no emulation switch, because the original fails here.

| layer | handling |
|---|---|
| product tests | `OriginalBugs521Tests.ACaveThatLeadsNowhereIsNoWayAndNoError` covers an idle entrance, an upward cave on level 0 and a downward cave on the last level |
| oracle, scenarios, frames | unaffected. A cave with a destination gives the same answers as before |
| persistence | unaffected. No stored field changes |

## 121. An upward cave needs a level above it (issue 521)

**Original.** `TCave.CanPlace` (`Cave.pas` 161) tests the level below a downward cave and accepts an upward cave on every level. Outside the edit mode the placement of an upward cave on level 0 then reads level -1.

**Port.** With the switch off, `Cave.CanPlace` rejects an upward cave on level 0. With the switch on, it accepts one as the original does.

| layer | handling |
|---|---|
| product tests | `OriginalBugs521Tests.ACaveNeedsALevelToLeadTo` pins both directions on both levels and the emulated answer |
| oracle, scenarios, frames | emulated. The hosts set the switch |
| persistence | unaffected. A load does not ask `CanPlace` |

## 122. An idle hero has no casting to cancel (issue 519)

**Original.** `THero.CancelCasting` (`Hero.PAS` 2264) compares the spell in progress with -1, but the idle spell id is 0, so the test is always true. A cancel for an idle hero queues a `THeroUpdateTE` that fails and stops the token run of that turn (`erDoneHalt`). The spell book shows its cancel button only while the hero casts.

**Port.** With the switch off, `Hero.CancelCasting` queues a token only for a hero with a casting in progress. With the switch on, an idle hero queues one too.

| layer | handling |
|---|---|
| product tests | `OriginalBugs521Tests.OnlyAHeroWhoCastsHasACastingToCancel` counts the queued tokens of an idle and of a casting hero under both switch states |
| oracle, scenarios, frames | emulated. The hosts set the switch |
| persistence | unaffected. No stored field changes |

## 123. A mana deficit ends the player's own global enchantments (issue 519)

**Original.** `TGlobalMagicControl.OutOfMana` (`Spells.PAS` 2747) starts its search with the last global enchantment of the world, whoever owns it, and replaces it only by a cheaper one of the player. A player without global enchantments ends those of the others, city enchantments included, one after another, until their upkeep covers the deficit. Every playing player gets the removed log (`EventLog.DistributeEventLog`). A player whose own enchantments all cost more than the last one ends that one too. A flood that ends stays in the list without upkeep until its water has gone (`TFloodEnchantment.Deactivate`, `GlobalEnchantmentSpells.pas` 1322). Any later deficit that reaches this step freezes while a receding flood is the last enchantment of the world, or belongs to the player in deficit. An upkeep of 0 is below every other, so the search picks that flood again and again, the deficit never shrinks, and the game hangs.

**Port.** With the switch off, `GlobalMagicControl.OutOfMana` ends the player's own global enchantments, the cheapest first and the last one among equals, until the deficit is covered or none is left. An enchantment without upkeep covers nothing and stays. Each step covers at least one point, so the loop ends. With the switch on, the original search remains. The freeze is not emulated. The loop stops when the picked enchantment has no upkeep and `Deactivate` returned false. The unit enchantments of the player go first in both cases (`PlayerMagicControl.OutOfMana`), as in the original. The city, watcher and smoke cloud enchantments stand in the global list and follow the same order.

| layer | handling |
|---|---|
| product tests | `OriginalBugs521Tests.AManaDeficitLeavesTheEnchantmentsOfOthersAlone` pins both switch states. `AManaDeficitTakesTheOwnCheapestEnchantmentsUntilItIsCovered` checks the order and the end. `AManaDeficitThatEndsAFloodComesToAnEnd` runs in both switch states and has a bound of 20 seconds |
| oracle, scenarios, frames | emulated. The hosts set the switch, so a compared run ends the enchantments the original ends |
| persistence | a save after a deficit holds the enchantments that remain. The format is unchanged |

## 124. Fire spreads into row 0 (issue 521)

**Original.** `TFire.NewTurnDone` (`Structur.PAS` 3561) accepts a neighbour with X of 0 or more and Y of more than 0, so a fire never spreads into the top row of a map. On a map of the original editor that row is border, which does not burn.

**Port.** With the switch off, `Fire.NewTurnDone` accepts row 0. With the switch on, it leaves the row out. The random calls differ only for a fire in row 0 or 1, and both rows are border on a map of the original editor.

| layer | handling |
|---|---|
| product tests | `OriginalBugs521Tests.AFireSpreadsIntoRowZero` pins both switch states |
| oracle, scenarios, frames | emulated. The hosts set the switch, and rows 0 and 1 of a compared map are border |
| persistence | unaffected. No stored field changes |

## 125. A ground effect of the independents ends early too (issue 521)

**Original.** `TPoisonPlant`, `THolyGround` and `TUnHolyGround` give back the ground under them when a new ground spell takes the hex, but only when their caster is a player above 0 (`PoisonP.pas` 236, `HolyG.pas` 240, `UnHolyG.pas` 238). Player 0 is the independents. An effect without a caster, which a map maker placed, has the player -1. The turn count of the same effects does include player 0.

**Port.** With the switch off, an effect of any caster with days left ends early. With the switch on, one of player 0 stays. An effect without a caster stays in both cases.

| layer | handling |
|---|---|
| product tests | `OriginalBugs521Tests.AGroundEffectOfTheIndependentsEndsEarlyToo` covers the three effects under both switch states. `MapFieldNotificationTests.RestoreTerrainRunsRealHolyGroundAndPoisonPlantWithGuardsInBothStates` keeps the effects without a caster |
| oracle, scenarios, frames | emulated. The hosts set the switch |
| persistence | unaffected. No stored field changes |

## 126. A hidden army is noticed inside true vision only (issue 521)

**Original.** `TAoWHSMap.UpdatePlayerSeen` (`AoWHSMap.PAS` 2359) sets the flag that shows hidden armies at the first owned hex inside the true vision radius and never clears it. The walk of an army or a structure starts on its own hex, so the flag is set for the whole sight range, and every hidden army in sight counts as seen. The flag has no defined value when no owned hex is inside the radius. The result is the day a player first and last saw another, which decides whom diplomacy knows.

**Port.** With the switch off, each hex decides the flag by its own distance. With the switch on, the flag stays set. The port starts it at false in both cases.

| layer | handling |
|---|---|
| product tests | `MapFieldQueryTests.UpdatePlayerSeenCarriesSeenAlwaysAcrossRadiusOnlyInTheOriginal` places a hidden army outside the radius, with and without an owned hex inside it, under both switch states |
| oracle, scenarios, frames | emulated. The hosts set the switch, so the compared first and last days are those of the original |
| persistence | a save holds the first and last days. The format is unchanged |

## 127. A move starts in every row of a high map (issue 521)

**Original.** `TMoveControl.SetupMove` (`MoveT.PAS` 1208) tests the row of the start against the width of the level. On a map higher than wide, a move from a row past the width fails the assertion `Invalid settings (TMoveControl)`. The editor of the original makes square maps only (`NewMapDialog.pas` 56 to 72).

**Port.** With the switch off, `MoveControl.SetupMove` tests the row against the height. With the switch on, it tests the width.

| layer | handling |
|---|---|
| product tests | `OriginalBugs521Tests.AMoveStartsInARowPastTheMapWidth` pins both switch states on a map of 3 by 6 |
| oracle, scenarios, frames | emulated. Every compared map is square, where both tests agree |
| persistence | unaffected. No stored field changes |

## 128. A terrain change at the right edge reports its hexes (issue 521)

**Original.** `THSMap.ChangeTerrain`, `ChangeTerrainEx` and `ClearTerrain` (`HSMAP.PAS` 284, 357 and 459) write the clipped right edge of the changed rectangle into its left edge. The reported rectangle then starts at the width of the map and holds no hex of it, and the overview map, which redraws from it, does not show the change. The view of the map redraws by its own mark. `TerrainChangedRad` (`HSMAP.PAS` 157) clips the same rectangle into the right edge.

**Port.** With the switch off, `GameMap.ChangedRectangle` clips the right edge. With the switch on, it keeps the original edges.

| layer | handling |
|---|---|
| product tests | `OriginalBugs521Tests.ATerrainChangeAtTheRightEdgeReportsItsHexes` pins the rectangle of all three routines under both switch states |
| oracle, scenarios, frames | emulated. The hosts set the switch, so the compared redraws use the original edges |
| persistence | unaffected. The rectangle is not saved |

## 129. A walk over neighbours stays on the map (issue 521)

**Original.** `TGroupDefenseSelector.Execute` (`AIGroup.pas` 1728) reads the field and the six neighbours of a group's location with no bounds test. `TMultiHexMO.OverrideTerrain` and `SortMapFields` (`MAPOBJ.PAS` 1067 and 1102) test the bounds only for a hex of the piece that has an overlay and no terrain, because the `or` in the condition has no parentheses around it. Beside an edge they read memory outside the field table.

**Port.** The three walks skip a hex off the map. There is no emulation switch, because the original reads undefined memory. Section 25 is the same rule for the flood.

| layer | handling |
|---|---|
| product tests | `OriginalBugs521Tests.TheDefendersOfACornerAreSoughtOnTheMapOnly` and `AWidePieceOverTheEdgeSortsAndChangesTheFieldsOnTheMapOnly` |
| oracle, scenarios, frames | unaffected. The border keeps a group and a piece off the edge of a compared map |
| persistence | unaffected. No stored field changes |

## 130. A failed draw is left out and the frame goes on (issue 618)

**Before this change.** A draw catch logged the exception and showed a message on every failure, including the same failure on the next frame. A cursor draw that threw left the frame procedure, so that frame did not scroll the map, and the exception ended the process when it reached the display loop. A battle effect whose NewFrame threw for a reason other than a checked overflow stayed not done, and a ranged attack waiting on that flag did not go on.

**Port.** The playable host records each distinct failure once. The key is the kind of item, the exception type and the first port frame outside the throw helpers and outside ImageDraw. The list holds 64 keys and then one line that further errors are not logged. Installing a game clears the keys. The player sees one message in the process, after the frame. The sentence and the default log name live with the other host messages (`InputFaultText.DrawLeftOutWithLog`, `InputFault.DrawLogName`). The host fills in the open log path. A host whose player cannot open the folders leaves that place out (`InputFaultText.DrawLeftOut`). The sentence has the language of the game (section 361). A test host and the headless host do not catch, so the same failure fails the run.

A failed window, control, map sprite or scanner strip counts as drawn, and the frame goes on to the next item. A cursor that cannot be drawn is not drawn, and its rectangle is stored once after the lock. A scroll failure, the window draw and a cursor failure are three records. ProcessSound, ShowFrameRate and ApplyMode are skipped for that frame when they throw. ApplyMode clears its changed flag before it works, so a failed mode change does not run again. A setup or an update records the kind Update. A deferred setup action and the return to the title stay fatal.

A picture draw can advance a presentation counter and the presentation random stream. A half-done draw leaves that consumed. Battle-effect NewFrame draws the rules random stream. A failed NewFrame marks the state unknown and marks the effect done, so a ranged attack that waits on the effect goes on. An effect that never built its path then fails in the attack's own handler. A checked overflow in that NewFrame, and in the effect Show, keeps the warning and does not finish the effect. A checked overflow in the unit sprite Show keeps the warning and returns. The stored wrap and the skipped blit stay as they were. A world-effect NewFrame failure still shows the dialog `Error during NewFrame` with the effect caption, and the frame goes on.

| layer | handling |
|---|---|
| product tests | `DrawFaultTests`, including a missing fog picture and a missing highlight picture as two records. `BattleAIOverflowShapeTests` pins the overflow warning, including the unit sprite Show, and the effect that keeps running. `RecoveryReview576Tests.NewFrameReportsTheErrorTextBeforeTheCaption` pins the world-effect dialog (deviations.md section 130) |
| oracle, scenarios, frames | unaffected. Fail-fast hosts rethrow, and a draw that is left out writes the pixels of the items that finished |
| persistence | unaffected. A draw failure is not saved state |

## 131. A stored spell page, an untranslated relation, a sorted file list and an empty seat (issues 645, 646 and 647)

**Original.** `TSpellBook.ShowCasting` (`AoWSpellBook.pas` 536) keeps the stored page when that page has no spell of the recalled type, and the page store lives for the process. `TRelationWindow.HighlightPlayer` adds `TDiplomaticRelationRStr` with no `TranslateRStr`. `TFileDialog.SortByName` (`AoWFileDialog.pas` 522) returns the folder rows to two of the three file lists, and a click then reads another row. The task bar and the start menu run a seated player's command while the seat is empty.

**Port.** The book opens that type on page 0, and starting a game clears the stored pages. The relation under a player shield goes through `TranslateResourceString`. The file window keeps one list of rows and copies that list into the three boxes. Those commands do nothing while the seat is empty. There is no emulation switch. The page is a view, the tooltip is a label, and the file rows are the dialog's own list.

| layer | handling |
|---|---|
| product tests | `DialogReview645Tests.SpellBookOpensAShortListOnPageZero`, `GameStartTests.StartGameClearsTheStoredSpellPage`, `RelationBandTests.APlayerShieldNamesTheRelationInTheActiveLanguage`, `FileDialogSortTests.AClickAfterANameSortUsesTheClickedFile` and `DialogReview646Tests.TaskBarAndStartMenuDoNothingWhileNobodyIsSeated` |
| oracle, scenarios, frames | unaffected. The page is not part of a compared trace, the tooltip is not drawn into a capture, and neither the file list nor the empty seat is a compared picture |
| persistence | unaffected. None of these values is a stored field |

## 132. Original writes refuse values outside their declared fields (issue 593)

**Original.** A narrow store keeps the low bits when range and overflow checks are off. A `Byte` field therefore accepts every integer and stores its low eight bits. A `Shortint` stored by `rwByte` keeps the same byte and reads back signed. Values outside the declared field are truncated in original saves, maps, packets and game set files.

**Port.** The game model holds natural-width integers. Original-image writers take those integers and refuse a value outside the declared Delphi field with `E_UNREPRESENTABLE`, naming class, member, value and bounds. Own JSON documents keep the whole value. A signed value stored unsigned has a named two's-complement mapping in the schema, so logical -1 round-trips through stored 255. Plain unsigned ids do not use that mapping. With `GateSwitches.EmulateOriginalBugs` on, the original low-bit write remains for comparison. The converter never enters that switch and stays strict.

An original write running beside an own save is best effort. Its refusal leaves the old original file intact, and the resource is stored inline in the new own document. The inline member is authoritative on reload. `RetrieveHssCrc` covers the whole own document whenever any resource came from it. Packet sends skip the refused packet and follow the existing connection-loss path. No packet reaches the peer, the transport stays open, and the sender retains a token the peer never receives. Campaign maps probe the real encoder and nest their own JSON form on refusal without a first-chance exception.

| layer | handling |
|---|---|
| product tests | `OriginalWidthTests` pins refusal, probe recording and the single switch. Natural-width loads keep values above 65,535. Mapping, packet, game-set and campaign tests pin the handled paths |
| oracle, scenarios, frames | emulated. Original writes keep the low bits as the original does |
| persistence | own format version 12 holds natural-width integers and logical signed values. Strict original export refuses values outside the declared field. Original-representable files keep their bytes |

## 133. A message finish shows the event a notice held (issues 645, 646 and 647)

**Original.** `TMessageDlg.FinishDialog` (`AoWMessageDlg.pas` 68 to 80) hides the window, runs the completion and releases the event. The original keeps no second event. A message replaces the one on screen.

**Port.** This item holds one event while a notice with no event is on screen. `MessageDialog.FinishDialog` shows that held event after the current event's completion, and a hide during the finish does not enter the method again. There is no emulation switch. The original has no held event, so a frame cannot show one.

| layer | handling |
|---|---|
| product tests | `DialogReviewFold3Tests.FinishDialogShowsTheHeldEvent` shows the held event after the finish |
| oracle, scenarios, frames | port only. No compared picture shows a held event |
| persistence | unaffected. The held event is not a stored field |

## 140. A hero spell without room for the hero is refused (issue 636)

**Original.** `Call Hero`, `Animate Hero` and `Resurrect Hero` (`GlobalSpells.pas` 1026, 1126 and 1264) look at the hexes within 29 steps of the caster and read the army of the hero at once. When no hex takes the hero, for example around a ship on a large sea or in a full cave, the read faults. The hero then counts as alive and has no place, and the mana is not charged.

**Port.** `HeroArrival` lists the heroes that have a free hex, before the cast starts and again when the hero arrives. A hero without one is not chosen. When no hero has one, the spell is refused with the text of the summoning spells, `No nearby summon location found`, and it costs nothing. A spell that takes several turns stays ready. With no hero at all the spells run as before and say that nobody answers. There is no emulation switch, because the original faults.

| layer | handling |
|---|---|
| product tests | `MissingSubject636Tests.AHeroSpellWithoutRoomIsRefusedAndCostsNothing` covers the three spells with and without room |
| oracle, scenarios, frames | unaffected. When every hero has room, the list and the random draws are those of the original |
| persistence | unaffected. No stored field changes |

## 141. A window without its unit closes (issue 636)

**Original.** The windows for healing, dispelling, disjunction, cosmagic surgery, construction and unit spells find their caster again by its id when the player confirms, and most of them read it without a test. In a simultaneous game an event of another player ends the caster while the window is open, and the read faults. The unit window keeps the freed unit itself. A queued order for a hero that is gone faults in `THeroUpdateTE.Execute` (`Hero.PAS` 2291), and the player sees an error message.

**Port.** `BaseWindow.HasSubject` tells whether what the window is about is still in the game. The window closes at its next update when it is not, and a button that acts on the subject calls `ValidateSubject` first, so it closes the window and does nothing else. `Troop.HasLeftGame` is the one test for a unit that is gone. A dead hero counts as gone, although the game keeps its id. `General.SelectedUnit` reads as none for a unit that leaves the game while it is selected. A hero who was dead before is shown, for example from the hero list of the realm window, which keeps a hero who dies while it is open. That hero has no player, so the window says that he has no leader. The original reads the leader of player -1 there and faults. A queued order for a missing hero does nothing and gives the result that the original gives after its error message. The arena window leaves out a unit that is gone, does not train it, and closes without the last one.

`UnitControl.FindUnitInPlay` finds a unit by its id under that test, and everything that finds a unit by id and then uses it as alive goes through it. The window for a hero's new level closes without its hero, and so does the offer of a hero to join. That offer does not open for a hero who is dead already. The offer of a party leaves out a unit that is gone and closes without the last one. The hero list of the realm window does not go to the place of a dead hero, and neither does the event of a ready spell, which does not open the spell book for him either. A queued scroll and a queued rebuild do nothing for a dead hero. The choice of a target on the map ends with its caster, for a storm too. `TStormSpell` names itself and not the caster as the source, so the original keeps the choice open and faults at the click.

| layer | handling |
|---|---|
| product tests | `MissingSubject636Tests` and `MissingSubjectWindow636Tests` cover each window at its update and at its button, with a unit that is not listed any more and with a dead hero. The second one opens a dead hero from the realm window and from a hero event, and it covers the hero upgrade, the offers of a hero and of a party, the realm list, the ready spell, the scroll, the rebuild and the storm. `JoinUnitListTests` lists the units of an offer. `UncheckedOwnerCastTests.UpdateTokenHaltsForANonHeroAndAMissingId` pins the queued order |
| oracle, scenarios, frames | unaffected. A compared window has its unit |
| persistence | unaffected. No stored field changes |

## 142. A missing farm, name or picture is left out (issue 636)

**Original.** These reads have no test for a value that can be missing. `TCrop.EndTurn` (`Crops.pas` 136) reads the player of the farm of a crop, and a map maker can place a crop with no farm beside it. `TCommandAbility.Uncommand` (`AoWAb.PAS` 5361) reads the data of the commanded unit one line before its test. `TCosmagicSurgeryEnchantment.GetName`, `TUnitEnchantmentAbility.GetSourceName` and the face of a hero after a cosmagic surgery read a unit, a leader and a face. The pictures of faces, items and terrain transitions read an image library that a broken install or a changed game set does not have.

**Port.** A crop without a farm belongs to nobody, and no army tramples it. A commanded unit without its data is set free and keeps its side. A name without its unit is empty, and a player without a leader is `Unknown`. A picture that is not there is not drawn. There is no emulation switch, because the original faults.

| layer | handling |
|---|---|
| product tests | `MissingSubject636Tests` covers the crop, the commanded unit, the enchantment and the resources without a library |
| oracle, scenarios, frames | unaffected. A compared game has these values |
| persistence | unaffected. No stored field changes |

## 143. A quick battle that nobody can decide ends (issue 635)

**Original.** `TFastCombat.ExecuteCombatRound` (`AIGroup.pas` 7268) ends a battle only after a round in which no unit did anything. A web and an entanglement hold an enemy and do no damage, and their estimate counts the hit points of the target as if it died. A Spider Queen that attacks three Battering Rams with their full hit points webs one of them in every round and never strikes, and the rams never fight back. The battle does not end. Its log grows until the list is full.

**Port.** With the switch off, `FastBattle.EndStalledBattle` ends such a battle after 1,000 rounds in a row in which nobody was able to decide anything: no hit point, no unit and no mana changed, and every command was a holding touch, or a holy touch on an undead unit that is immune to it, on a target that is not able to fight. The result is that of a round in which nobody does anything, `Cannot inflict damage`, so the attacker stays where it is and the defender keeps the place. A second limit of 2,000 rounds without any change ends every other battle that nobody can change. A damage command hits with a chance of 10% or more and a deadly touch succeeds with 1% or more, so a battle that still has an outcome passes that limit with a chance below 1 in 100 million. With the switch on, neither limit counts.

The first limit is that high because the held units decide whether a holder strikes. A queen strikes only when every free ram is worth less than a hit, for example a ram that lost two hit points. She wins then, after many rounds in which she only webs. Three queens won all of 160 battles against seven rams with one of them damaged. The longest run without a hit was 179 rounds, and two of the 160 battles had one of 100 or more. Against eight rams the longest was 428 rounds in 40 battles. From the way the lengths fall off, the limit cuts fewer than 1 in 1,000 battles of either kind. For eight rams this is an estimate from those 40 battles, about 4 to 8 in 10,000, and three queens against nine or more rams were not measured and are cut more often. A battle that runs to the limit takes 0.06 to 0.23 seconds in a Release build, up to 0.9 seconds the first time. While it runs, its log holds 6,000 to 10,000 entries, which is 0.7 to 0.9 MiB of memory.

The log of a battle that one of the limits ends is shortened. Every player who took part or sees the place keeps the log for three days, and a save writes each of these logs. `FastBattle.ShortenLogbook` keeps the rounds up to the last change, five rounds after it and the last five rounds, and puts one header such as `Round: 10 - 999` in place of the rounds between them. The replay shows that header and goes on with the last rounds. About 110 to 140 entries stay. With one such battle on each of 20 days and two players who keep its log, a save of 3.2 MB grows by 0.24 to 0.36 MB, and it does not grow after the third day. With the whole logs it grew by 9.9 to 13.0 MB.

| layer | handling |
|---|---|
| product tests | `StalledFastBattleTests` fights with the units of the installed game: a Spider Queen and a Black Spider against rams, a damaged ram, two queens against five rams, three against seven, units that fight back, two units that rarely hit, and the switch on. `TheLogOfAStalledBattleLeavesOutTheRoundsInTheMiddle` reads the shortened log and plays it to its end |
| oracle, scenarios, frames | emulated. The hosts set the switch |
| persistence | no stored field changes. The log of a stalled battle holds fewer entries. The counts belong to a battle that runs in one event |

## 144. The mana income of a turn counts for the victory (issue 638)

**Original.** `TPlayerMagicControl.NewTurn` (`Spells.PAS` 2136) stores the new amount of mana and then calls `SetMana` with the same amount. `SetMana` tests for the victory only when the amount changes, so the income of a turn does not count. The victory comes with the next spell or gift. `TPlayer.SetGems` tests at every call, so gold has no such gap.

**Port.** With the switch off, `PlayerControl.NewTurn` tests for the victory when the start of the turn is complete. A victory gives the armies and the structures of the losers to the independents, so the test does not run inside the walk that starts the turn of every object. With the switch on, there is no test.

| layer | handling |
|---|---|
| product tests | `OriginalRules638Tests.TheManaIncomeOfATurnCountsForTheVictory` pins both switch states above, at and below the bar. `AVictoryByManaIncomeComesAfterTheWholeTurnStart` has a loser with a city, an army and a global enchantment, and an ally |
| oracle, scenarios, frames | emulated. The hosts set the switch |
| persistence | unaffected. No stored field changes |

## 145. A bridge over underground ice is a way (issue 655)

**Original.** The movement table (`AoWEPACK.dpl`, file offset 0x1E72FC) holds -1, impassable, for underground ice with a road and with a bridge, for all eight kinds of movement. The same ice alone costs 4, and a bridge over surface ice, water, underground water, lava or coast costs 3 on foot and 4 in the air. The game ships a bridge resource for underground ice, so such a bridge stands on a map as a wall. Nobody enters it, no path crosses it, and an army on a bridge over underground water keeps Path of Frost from freezing that water. Freeze Water skips every hex with an army by its own rule.

**Port.** With the switch off, `MovementTables.CreateMovePointTables` takes the two entries of each kind of movement from surface ice: 3 for walking, forestry, cave crawling and mountaineering, 4 for flying, and impassable for swimming, lava crossing and tunneling alone. Every shipped unit that crosses lava or tunnels also walks or flies. Underground ice without a bridge is open to lava crossing at 4, as in the original, so a unit of a mod with lava crossing alone walks on the ice beside the bridge and not over the bridge. Every reader of the movement points starts from these tables, so path finding, transports, the computer players and battles agree. A battle on such a bridge opens `TCMaps/BrUIA000.HSM`, `BrUIB000.HSM` or `BrUIC000.HSM`. Their way over the bridge is a road on wasteland, so the two entries change nothing on them. With the switch on, the entries stay -1. The tables are built once per process, at their first read. No road resource exists for underground ice, so the road entry changes no map.

| layer | handling |
|---|---|
| product tests | `FrozenBridge655Tests.UndergroundIceCostsWhatSurfaceIceCostsUnderARoadAndABridge` compares all 256 sets of movement, and `AnArmyCrossesAnUndergroundBridgeOverIce` finds the path of a walker, a flyer and a tunneler, each under both switch states. `ATacticalBattleOnAnUndergroundBridgeOverIceIsPlayedToItsEnd` and `AFastBattleOnAnUndergroundBridgeOverIceEnds` cover the three battle maps. `EngineStartupSnapshot.json` holds the tables of the port |
| oracle, scenarios, frames | emulated. The hosts set the switch before the engine starts |
| persistence | unaffected. The tables are not saved |

## 146. Ice under a bridge melts (issue 655)

**Original.** A hexagon bridge keeps its terrain in a field of its own (`FTerrain`, `HxBridge.pas` 100), which a load takes from the resource and a placement from the map field. A terrain change replaces the resource only (`HxBridge.pas` 327 and `MAPOBJ.PAS` 848). When the water under a bridge freezes, the bridge takes the picture for ice and still answers water. The map field reads its terrain from the bridge, so it goes back to water, and Path of Frost, Freeze Water and Ice Storm place no melting timer. The next load takes the terrain from the resource. The hex is then ice without a timer and stays ice for the rest of the game. A Fire Storm leaves the ice under a surface bridge for the same reason. It happens on the surface and underground. `TBridge` and the roads answer the terrain of their resource and do not have the defect.

**Port.** With the switch off, `HexBridge.SetResource` takes the terrain of the new resource. The hex freezes at once, holds a timer across a save and a load, and thaws like every other hex. With the switch on, the bridge keeps its old terrain. Ice without a timer in a save from before this change stays, because the save does not tell it from the ice of the map.

| layer | handling |
|---|---|
| product tests | `FrozenBridge655Tests.ABridgeThatFreezesThawsLikeEveryOtherHex` covers the three ways to freeze, with and without a save and a load, and `AFireStormMeltsTheIceUnderASurfaceBridge` the other direction, each under both switch states. `AnArmyOnTheBridgeStaysWhenItFreezesAndThaws` keeps the army under both switch states |
| oracle, scenarios, frames | emulated. The hosts set the switch |
| persistence | the format is unchanged. A save holds the resource of the bridge, and now also the timer of the ice under it |

## 147. Land that a player never saw is not visible (issue 521)

**Original.** `TAoWHSMap.TerrainVisible` (`AoWHSMap.PAS` 1559) starts with the answer yes when exploration is on. Its four siblings start with yes when exploration is off. In a game with exploration a player hears the storms of the others and gets the animations of their terrain spells on land that he never saw.

**Port.** With the switch off, a hex is visible when the seated player explored it or when exploration is off. With the switch on, the test is that of the original. The answer decides sounds and animations only.

| layer | handling |
|---|---|
| product tests | `OriginalRules638Tests.LandIsVisibleWhenItIsExploredOrExplorationIsOff` pins both switch states |
| oracle, scenarios, frames | emulated. The hosts set the switch |
| persistence | unaffected. No stored field changes |

## 148. A loaded map reports an open edge (issue 521)

**Original.** The editor closes every level with six rows of border terrain (`TAoWHSMap.InitializeMapLevel`, `AoWHSMap.PAS` 2261). The path search and other walks over neighbors rely on it and have no test for the edge. Nothing tests a loaded map.

**Port.** `MapLevel.ValidateMapBeforeChildren` tests that the outer six rows on every side of a level are border terrain, as the editor writes them, and adds a message to the `MapValidationReport`, as the checks of cities and teleporters do. The validation of a map in the editor (`StrategicMap.ValidateMap`) fails on an open edge too. Every load of a map runs the check and writes the message to the log. The map still loads. All 96 shipped and published maps pass, with six rows on each of their 212 levels.

| layer | handling |
|---|---|
| product tests | `OriginalRules638Tests.AMapReportsAnOpenEdge` and `AMapReportsOneOpenHexOnEachSide`. `PublishedCustomMapTests` tests the sixteen published maps |
| oracle, scenarios, frames | unaffected. Every compared map has its border |
| persistence | unaffected. No stored field changes |

## 150. A failure of the battle AI ends its turn and not the battle (issue 657)

**Original.** `TTCAI.EvalBattle` (`AoWTC.pas` 1628 to 2145) plans a turn in six states, one state per frame. Each state is one `try`, and its `except` shows a message. The step to the next state is the last statement of the `try`, so a throw skips it. The next frame runs the same state with the same units again, and a throw that repeats shows its message for ever. The other player never gets a turn.

**Port.** The states have one failure end, `BattleAI.EndTurnOnFailure`. A throw in the states 0 to 4 sets the status to done, drops the planned moves and starts the next turn at state 0. `CombatMap.NewFrame` then ends the turn through its normal path. The battle goes on, and the next turn of that player plans anew. In state 5 the move that failed leaves the list, the selected ability and spell of its unit are cleared, and the next move is tried. A selection that a player on Auto made before is cleared as well. State 5 cuts the move points of a unit before it sends the event of a move, and a move that failed before its event gives them back. A move that failed after it sent its event counts as sent, so no second move starts beside that event. When no move is left, the turn ends as it does without a failure.

The report is the one of section 29 (`TacticalArithmetic.ReportFailureOnce`): the first failure of a turn logs at error and shows the original dialog, and a later failure of the same turn logs at debug and shows none. The next turn reports again. The status is set before the report, so a fault in the report still ends the turn. A checked overflow takes the same end, because the same operands overflow again. The combat tokens keep their overflow rule (section 29), because only the ranged token has checked counters and neither one repeats. The delay stores the wrapped value before it throws, so the next call goes on from another value. The other counter counts the random tries for a landing hex, and each call starts it anew.

The eight catches inside the work on one unit or one target stay as they are. The state goes on to the next unit after them. A throw outside the states, such as in `TokenManager.PlayerReady`, leaves the method as before.

A tactical battle has no round limit. When the computer plays both sides and both fail in every turn, the rounds go on without end, with one message for each failed turn. A player at the screen ends this with Auto off. A headless host relies on its frame limit.

| layer | handling |
|---|---|
| product tests | `BattleAIFailureTests.AFailedPlanEndsTheTurnOnceAndTheBattleGoesOnToItsEnd` fails the first turn of a whole battle in each of the states 1 to 4, and `AFailedUnitListEndsTheTurnOnceAndTheBattleGoesOnToItsEnd` in state 0, with a checked overflow as a second case. Each reads one dialog, one error entry, a turn of the other player and the end of the battle. `AFailedMoveIsDroppedAndTheNextOneRuns` puts two failing moves before the good ones. `AMoveThatFailsBeforeItsEventKeepsTheMovePointsOfItsUnit` fails a move after the cut of its move points. `AFailureAfterTheMoveWasSentLeavesTheRestOfTheTurnAlone` fails the camera after the move sent its event |
| oracle, scenarios, frames | unaffected. A battle without a failure runs the same statements and the same random draws |
| persistence | unaffected. The plan of a turn is not stored |

## 151. A computer hero looks for cover from its own hex (issue 657)

**Original.** In state 4 a hero that has nothing to do compares the safety of its own hex with the hex of every other own unit. When another hex is safer, it takes the path to that unit and moves to the last hex before it. `Settings.SetSourcePos(U.FUnitHS.GetXhx, U.FUnitHS.GetXhx, 0)` (`AoWTC.pas` 1981) starts that path at (X, X) in place of (X, Y). The hero goes to the wrong side of the unit, or it stays when (X, X) has no way to the unit.

**Port.** With the switch off, the path starts at the hex of the hero. With the switch on, it starts at (X, X).

| layer | handling |
|---|---|
| product tests | `BattleAIFailureTests.AHeroLooksForCoverFromItsOwnHex` moves a friend to a hex where the two starts give different answers and compares the chosen hex with the path from each start under both switch states |
| oracle, scenarios, frames | emulated. The hosts set the switch |
| persistence | unaffected. No stored field changes |

## 152. A target whose ship is gone is dropped (issue 636)

**Original.** The target finder stores the id of the transporter that a target needs. `TAIGroupTargetSelector.Process` in state 20 (`AIGroup.pas` 3718), `TAIGroup.SetupTarget` and `TAIGroup.SetupTargetEx` (`AIGroup.pas` 314 and 283) look the unit up and pass the result to `AddTransporter` without a test. In a simultaneous game another player moves between two frames of the search and sinks the ship. The read of nil raises an access violation, and the group loses the rest of its day.

**Port.** `AIGroupTargetSelector.Validate` runs before the states of each frame. It drops a target whose transporter is gone together with the targets that are gone themselves, and the search goes back to state 0 or 10 as it does for those. State 21 keeps its target, because the group moved already. `AIGroup.SetupTarget` leaves the group without a target and answers false. A transporter is gone when no unit has its id, when the unit was killed, or when it belongs to another player than the group.

| layer | handling |
|---|---|
| product tests | `OriginalAIBugTests.ASunkShipDropsTheTargetAndTheNextOneIsTaken` and `ASunkShipOfTheLastTargetEndsTheSearch` run the states 20, 22 and 32 with an unregistered ship. `SetupTargetTakesOnlyAShipOfTheGroup` covers both `SetupTarget` methods with a ship that is there, one that is gone and one of another player |
| oracle, scenarios, frames | unaffected. A compared run with a missing ship raises the access violation in the original |
| persistence | unaffected. The targets of a search are not stored |

## 153. A group whose move fails eight times without progress ends its day (issue 657)

**Original.** `TAIMoveExecuter.Process` (`AIGroup.pas` 6257) catches every exception and sets `mesInvalidated`. `TAIGroupControl.MoveExecuterDone` (`AIGroup.pas` 1084) then sets the state of the group back to 0, and the group plans its day anew. Most groups make the same plan again, and it fails again. The turn of the computer player never ends, and no message is shown. A wandering group draws its target at random, so it gets another target on each plan and goes on until one works.

**Port.** `AIMoveExecutor.HasFailed` tells a move that threw from one that another change invalidated. The two reads of an empty army list that raise an access violation in the original count as a throw. After a failure the group plans anew, as in the original. `AIGroupControl` counts the failures that leave the group with the same sum of move points. After the eighth one its day ends as `AIGroupControl.Process` ends it after a throw of its own, so a group that draws its target has seven more tries. The count starts again when the move points changed, because the group moved. A move that ends without a failure and without progress leaves the count as it is.

In the main phase the group stands for the rest of the day. In the loop phase `GroupControlLoopAIPlayerAction.Activate` clears the done flag of every group for each cycle, so there the group ends its cycle and is tried again in the next one.

| layer | handling |
|---|---|
| product tests | `OriginalAIBugTests.AMoveThatFailsAgainWithoutProgressEndsTheDayOfTheGroup` reads eight plans and the end of the day. `AMoveThatFailsAfterProgressIsPlannedAgain` changes the move points between the failures, and `AMoveThatEndsWithoutAFailureDoesNotHideTheFailedOnes` puts an invalidated move between them, which does not start the count again. `FailedMoveTests.AGroupWhoseThirdTargetIsGoodMovesThere` fails two moves of a real army and reads the arrival of the third |
| oracle, scenarios, frames | unaffected. No compared run has a move that fails eight times |
| persistence | unaffected. No stored field changes |

## 154. A path search that throws leaves the path finder free (issue 657)

**Original.** The map and the tactical battle have one path finder each. `TMoveControl.Activate` (`MoveT.PAS` 1460) marks it as in use and asserts that it was free, and `Deactivate` frees it. `ProcessMove`, `CanMove`, `CalculatePath` and the target finder of the computer player call `Deactivate` only when the search ends well. After a throw inside a search the path finder stays in use, and every later search fails on the assertion, the ones for the units of the player included.

**Port.** Each of these searches frees the path finder in a `finally`, and `Activate` frees it when it fails after it marked it. The assertion stands before that, so a search inside another one still fails and leaves the outer one alone. Without this change the sections 150 and 153 do not help much after a throw inside a search, because the next move and the next group fail as well.

| layer | handling |
|---|---|
| product tests | `FailedMoveTests.ASearchThatThrowsLeavesThePathFinderFree` lets each kind of search throw on a real map and reads a good path after it. `BattleAIFailureTests.AFailedMoveIsDroppedAndTheNextOneRuns` does the same for a move in a battle |
| oracle, scenarios, frames | unaffected. A search that ends well frees the path finder at the same place |
| persistence | unaffected. The path finder is not stored |

## 155. A group gives no order to a place that it no longer owns (issue 636)

**Original.** The computer player lists the places of a group that can produce units, and the group orders its units there in a later frame. `TAIGroupProductionLocation.Validate` (`AIGroup.pas` 903) always answers true. In a simultaneous game another player can take or raze a place between the two frames. The order then empties the queue of the new owner and spends the gold of the new owner. A razed place has no owner, and the order fails there.

`TAIGroup.UnitProduced` (`AIGroup.pas` 446) removes the finished unit from the production list of the group only when the group has a leader. Without one, the list goes on to name a unit that is no longer in production and that can die.

**Port.** `AIGroupProductionLocation.Validate` answers whether the owner of the place is the player of the group. The production step asks it before it chooses, and it chooses and orders in the same frame. `AIGroup.UnitProduced` removes the entry in every case.

| layer | handling |
|---|---|
| product tests | `OriginalAIBugTests.OnlyAPlaceOfTheGroupStaysInTheListOfProductionPlaces` reads a place of the group, one of another player and one without an owner. `AProducedUnitLeavesTheProductionListOfAGroupWithoutALeader` reads the list after the unit is done |
| oracle, scenarios, frames | unaffected. The finder lists only places of the player, and in a classic game none of them changes its owner before the order |
| persistence | unaffected. Neither list is stored |

## 156. The doubled price of a Mastery counts everywhere (issue 661)

**Original.** While a Mastery is active, a spell of the opposite sphere costs the double mana, for every player. `THero.CastingMana` (`Hero.PAS` 2098) gives that price, and only a part of the game asks for it.

- In a battle the spell book tests the normal price and shows a spell as ready that a click then refuses. The computer player and the automatic battle test the normal price and charge the doubled one, so the channeling points and the mana go below what the caster has.
- Slow, Entangle, Turn Undead, Mind Decay, Recall Spirits and Animate Dead charge the normal price in an automatic battle.
- On the world map the book shows and tests the doubled price, and then every spell that does not act on chosen units charges the normal one. The computer player tests and charges the normal one.
- The page of the research, the window of the magic and the window of the wizard's tower show the normal price.

**Port.** `Spell.CastingMana` gives the price, and `Troop.CastingMana` asks it. Every test, charge and display reads it through these two or through the mana that the token of the cast carries. A hero of the computer player on the world map that lacks the points for the doubled price prepares the spell over several turns, as the hero of a player does.

A spell that the hero cannot cast in a battle is grey in the book. Its line shows the reason after the price, in the words of a refused cast, in place of the number of turns and the upkeep. A battle has no later turn for a cast in preparation. The line does so for every reason, also without a Mastery.

With `GateSwitches.EmulateOriginalBugs` each place has the price of the original (`Spell.GetCastingManaWithOriginalSlip`), and the book has the text of the original.

| layer | handling |
|---|---|
| product tests | `DoubledManaTests` has the three kinds of caster in a battle, each with the exact points and with one less: `TheBookOfABattleShowsASpellAsAClickOnItAnswers`, `AComputerHeroCastsOnlyWithTheDoubledPoints` and `AHeroInAnAutomaticBattleCastsOnlyWithTheDoubledPoints`. `EverySpellOfAnAutomaticBattleTakesTheDoubledPrice` and `EverySpellOfTheWorldMapTakesTheDoubledPrice` go through all spells. `AComputerHeroOnTheWorldMapPreparesASpellThatItCannotPayAtOnce` reads the preparation. `OriginalDialogBugTests.WizardTowerPricesFollowTheOriginalOnlyUnderEmulation` reads the window of the tower |
| oracle, scenarios, frames | emulated. The compared runs keep the prices and the texts of the original |
| persistence | unaffected. The price is not stored, and a spell in preparation is stored as before |

## 157. A placed bridge leaves the map level alone (no issue)

**Original.** `TBridge.PlaceHX` (`HSEPack/Bridge.pas` 63) runs `TMapField(OldOwner.Owner).UpdateOverlayType` when the bridge already has a place. The owner of a map field is a map level, so a routine for a map field runs on the memory of a map level. Its result is undefined. No input from play was found that places a bridge a second time.

**Port.** `Bridge.PlaceHex` has no such call. It updates the overlay of the new field, as the original does.

| layer | handling |
|---|---|
| product tests | none. The original has no defined result to compare with |
| oracle, scenarios, frames | unaffected. No compared run places a bridge a second time |
| persistence | unaffected |

## 158. A save is read before the running game closes (issue 645)

**Original.** `LoadGame` (`AoWWinMan.pas` 289) calls `CloseHSM` before it loads the file, and it stops the music before that load. `LoadCampaign` (`AoWWinMan.pas` 256) closes the running map first as well. `THSEngine.LoadHSM` (`HSEngine.pas` 5179) frees the current map before it reads the file. A file that cannot be read then has no running game.

**Port.** `General.LoadGame` reads the save beside the installed map. The music stops and the new map is installed only after that read returns a map. A save that cannot be read reports the drops, recalls a pending exit and leaves the installed map and the music as they are. The file dialog reads a map or a campaign to the end before it closes the running game. `InstallPreparedCampaign` closes the running map only after the campaign and its started map have been read. There is no emulation switch. Section 88 records a throwing dispose of the old map. This section records the order of the read and the close.

| layer | handling |
|---|---|
| product tests | `DialogReview645Tests.ARefusedGameLoadLeavesTheInstalledMap` reads a missing game and keeps the installed map. `DialogReviewFold3Tests.LoadGameClosesTheRunningGame` reads a game that loads and closes the running one. `DialogReviewFold3Tests.ANarrowLoadRefusalKeepsTheRunningGameAndShowsTheErrorAfterWindowsReturn` keeps the running game when activation refuses the file. `DialogReviewFold3Tests.ARefusedMapLoadClearsExitPending` and `ARefusedCampaignLoadClearsExitPending` keep the running map when the named file is missing. `FileDialogPreviewErrorTests.ARefusedCampaignOpenKeepsTheMapAndTheCampaign` keeps the map and the campaign when the campaign file is refused |
| oracle, scenarios, frames | unaffected. A compared run cannot show the kept game, because the original has already closed it |
| persistence | The save is read beside the installed map. A refused file does not replace the installed map |

## 159. Loading the same name from another folder asks, and a save on exit remembers a usable name (issue 666)

**Original.** A load compares the running file with `FDirectory` plus the typed name (`AoWFileDialog.pas` 361 and 367). `FDirectory` is the folder of the last finished open or save (272, 377, 403), not the folder on screen. A file of the same name in another folder therefore counts as the running game, and a modified game reloads with no "save game?" question.

A save on exit or by e-mail stores the extension on the event and stores `FLastFileName` as the name with that extension cut off (`AoWFileDialog.pas` 393 and 402). The next Open fills the box from `FLastFileName` (494). That name has no file, so Open does nothing.

**Port.** A load compares the running file with the folder on screen plus the typed name (`FileDialogWindow.OpenbutClick`). A different folder is a different file, and a modified game asks before it loads.

A save on exit or by e-mail stores the name `FileBoundary.WriteName` returns, extension included, on the event and in `LastFileName`. The next Open fills the box with that name, and Open loads the file.

| layer | handling |
|---|---|
| product tests | `FileDialogRegressionTests.LoadingTheSameNameFromAnotherFolderAsksToSave` reads the question. `ASaveOnExitRemembersANameTheNextOpenCanLoad` reads the name the next Open fills in, and that name is a file |
| oracle, scenarios, frames | unaffected. No compared run loads a same-named file from another folder or opens again after a save on exit |
| persistence | unaffected. The remembered name is not a stored field of the save |

## 160. A list action follows the row, and the place walks end (issue 666)

**Original.** A sort moves the rows and leaves the highlight on the old index. The text, the numbers and the button beside the list stay with that index, so they describe another row, and the action uses the row now at the index.

Disjunction stores the enchantment id when a row is chosen (`AoWDisjunctionDlg.pas` `SelectEnchantment` 137, the id at 146). A sort does not choose again (`SortEnchantments` 116, the clicks at 220 and 228). Cast uses the stored id, so the highlight and the cast can name two enchantments. Nothing rebuilds the list when an enchantment ends. `UpdateEnchantments` calls `UpdateChance` (113) and nothing calls that when an enchantment ends, so the mana line stays as it was. The next `UpdateChance` (126) shows the spell cost plus the mana from `GetMana`, and a missing enchantment makes that mana -1 (`GlobalSpells.pas` 851). `CanCast` (883) ends at 912 with the result false and leaves the reason untouched.

City migration sorts and does not choose again (`AoWCityScreen.pas` `SortMigration` 537, `UpdateInfo` calls it at 421, the clicks at 972, 979 and 986). `SelectMigration` (549) writes the turns, the relation text and the Migrate button. A rebuild calls `SelectAction`, and Migrate then chooses index 0 (687).

The magic window sorts and does not choose again (`AoWMagic.pas` `SortEnchantments` 159, `SortGlobalEnchantments` 171, `SortPowerSources` 182, the clicks from 476). A rebuild of the own list and of the global list chooses the old index (`RefreshMagicWindow` 229, `RefreshGlobalMagic` 248). The power list is filled and not chosen again (205). Dispel reads the row at the index.

Previous and Next walk the seated player's structures (`AoWProdScreen.pas` 896 and 918, `AoWCityScreen.pas` 1168 and 1190). Previous with a start of -1 wraps before the loop, so a non-empty list never returns to -1. Next with a start of -1 ends when it finds a match, because the match sets the index back to the start before the loop test. An empty list makes Previous leave and makes Next read past the end. The production window and the city window close when that place changes to another player (`PlaceChanged` 313, `CityChanged` 376). Those closes do not read Debug Mode. Debug Mode lets the info window open another player's structure (`AoWInfoWin.pas` 607).

**Port.** The selection follows its object across a sort and across a rebuild. The text, the numbers and the buttons beside the list are set again for that object. A sort scrolls the row into view. A rebuild scrolls that row into view only when it was visible before the rebuild. Otherwise the offset stays, clamped to the new length. When the object is gone, nothing is selected and the action is not possible. Disjunction, city migration, and the magic window's own enchantments, global enchantments and power sources share this. Migration follows the race, because a rebuild makes new items. The others follow the object.

A city change runs `UpdateInfo`, which tells `SelectAction` that the call is a rebuild. `SelectAction` hides the Migrate button with the other actions, then chooses the held race again, so the button, the turns and the relation text are set for that race. When the race is gone, nothing is selected and the button stays hidden. Every other call of `SelectAction` chooses the first race.

Disjunction refuses with "The enchantment can no longer be chosen". The mana line shows the spell cost alone while nothing is selected. The line changes when `UpdateChance` runs, on a chosen row or a move of the chance slider, not at the moment the enchantment ends.

With `GateSwitches.EmulateOriginalBugs` the disjunction highlight stays on the index, the list is not rebuilt, the mana line keeps the formula, and the refusal stays empty. A migration sort and a magic sort also leave the index, and a migration rebuild chooses index 0. A compared cast names an enchantment, so those runs keep the original numbers. The place walks are not emulated. The hang is not kept.

With Debug Mode on, the production window and the city window of another player stay open across an update. A capture still closes them, because the structure event has no Debug Mode check. Previous and Next still end when the shown place is missing from the seated list or the list is empty. With three places, Next walks first, second, third, first, and Previous walks the other way.

Leader abilities and hero abilities stay on the index. The change there can be undone. The realm lists clear the highlight. The unit ability lists clear the highlight and hide the ability button.

| layer | handling |
|---|---|
| product tests | `Issue666WindowTests` reads the disjunction highlight after each sort, after another enchantment ends, and after the selected one ends, with and without the switch. It reads the migration race and its text, the magic rows and the Dispel buttons after a sort and after a rebuild, the scroll that keeps the held row in view after a sort, and the offset a rebuild leaves when that row was not in view. It reads the Migrate button after a city change and after a queue order followed by the Migrate box. It reads both walks for an empty list, a missing place, a listed place, a capture and a click, Debug Mode for both windows, and Previous and Next across three places |
| oracle, scenarios, frames | emulated for the disjunction highlight, the mana line, the empty refusal, and the index a migration sort or a magic sort leaves behind. The place walks are not emulated. No compared run sorts those lists or opens those walks on a missing place |
| persistence | unaffected. The highlight and the walk index are not stored |

## 161. The pop-up option for a rebellion counts for a desertion (issue 670)

**Original.** `TArmy.Desert` (`Army.PAS` 2104) chooses the occasions that open the window of a desertion: always a click in the logbook, and with the pop-up option "rebellion" also the event itself and, in hot seat, by e-mail and in simultaneous turns, the next start of a turn. `TArmyInfoEventLog.ReadWrite` (`Army.PAS` 273) does not store them. Every player receives a copy of the log, a copy is a write and a read, and a new log opens on all three occasions. So the window opens with the option off too. The log of a party that joins (`Army.PAS` 2389) opens only on a click, and it loses that choice in the same way.

**Port.** `ArmyInfoEventLog.Triggers` is a member of the own format with the port id `1073741835`. A copy, a save and a load keep it. The member is absent when the log opens on all three occasions, so a version 12 document from before the member loads as it did. The option is read when the party deserts, as the original reads it, and not when the window opens.

With `GateSwitches.EmulateOriginalBugs` the member is neither written nor read.

| layer | handling |
|---|---|
| product tests | `EventWindowBattle670Tests.TheRebellionOptionDecidesTheDesertionWindow` lets a party desert in the whole game with the option on and off, for one player and in hot seat, and reads the window, the start of the next turn and the click in the logbook. `StoredMemberLoadTests.ArmyInfoLogTriggersRoundTripTheStoredValue` reads the copy, the load, the absent member and the emulation. `PortProjectionTests.TheTriggersOfAnArmyInfoLogDrop` reads the export |
| oracle, scenarios, frames | emulated. The compared runs open the window as the original does |
| persistence | one optional member of the own format. The export to an original file refuses it, as it refuses the other port members |

## 162. A new map starts without the items and the battle unit of the last one (issue 669)

**Original.** The close of a map raises no deselect event, so the start of the next game (`StartGame`, `AoWWinMan.pas` 307) deselects the army and the structure by hand. It leaves out the items on the ground. The info window tests its item bag before the structure (`AoWInfoWin.pas` 167), so after a load with items selected the center button of a structure moves the view to the place of a freed item bag. The port threw there. The selected unit of a battle also outlives a battle that ends without a deselect event.

**Port.** `General.StartGame` also calls `MapEvents.TheMapItemsDeselected` and clears `General.CombatUnit`. `CombatMapEvents.CombatMapDeactivateMap` clears `General.CombatUnit` at the end of every battle.

| layer | handling |
|---|---|
| product tests | `GameStartTests.StartGameForgetsTheItemsAndTheBattleUnitOfTheLastMap` reads both after a start. `EventWindowBattle670Tests.TheEventQueueWaitsForEachBattleAndKeepsItsOrder` reads the unit after a battle |
| oracle, scenarios, frames | unaffected. No compared run loads a map while items are selected |
| persistence | unaffected. Neither is stored |

## 163. Sound switched on in the dialog has the chosen volumes and music (issue 669)

**Original.** A new sound system starts at full volume and plays no song. The start of the program sets the two volumes after it (`AoWUnit.pas` 287). The three sound qualities of the sound dialog (`AoWSoundDlg.pas` 264 to 328) start the system after "none" and set nothing. The effects then play at full volume until a slider moves, and the music stays silent until the next scene.

**Port.** `SoundDialog.StartSoundSystem` sets both volumes from the sliders and plays the first song when music is on. A change from one quality to another keeps the running system and does not start the song again.

| layer | handling |
|---|---|
| product tests | `SoundDialogStartTests.AQualityAfterNoneStartsWithTheSliderVolumesAndTheMusic` has the three qualities, and the highest one with music off |
| oracle, scenarios, frames | unaffected. No compared run opens the sound dialog, and none plays sound |
| persistence | unaffected |

## 170. The first hero of a campaign mission (issue 673)

**Original.** `TPlayer.UpdateHeroJoin` offers a hero on day 1 when `Heroes` holds one hero and the leaders are not fixed. In a campaign that one hero is the leader. Day 1 removes the leader from the list in other games only (section 64).

**Port.** Section 101 changed the test to an empty list. That is right where the leader is gone from the list, and it took the first hero from a campaign player, whose list still holds the leader. The port now asks that no hero other than the leader is in the list. Both cases follow from that rule. Two rare cases differ from the original. A player whose one listed hero is not the leader gets no offer, and a campaign player with an empty list gets one. No stock campaign map has such a player.

A census of day 1 over the stock campaign maps (both campaigns, new games, no hero carried over) gives the same hero to the same player in the port and under emulation. The human player gets a hero in eight missions: Dwarf4, Elf1, Lizardman2, Lizardman3, Orc1, Orc2, Undead2 and Undead4. In Undead4 the hero waits at another of the four cities, because the random draws before that point differ. No computer player gets one.

| layer | handling |
|---|---|
| product tests | `Day1LeaderRemovalTests.ACampaignPlayerWithOnlyTheLeaderGetsTheFirstHero` has the leader on the map and off it, a human and a computer player. `ALoadedSaveOfDay1KeepsTheAnswer` opens a save of day 1. `ACompanionOrFixedLeadersPreventTheFirstHero` and `ACompanionOfARemovedLeaderPreventsTheFirstHero` have the cases without an offer |
| oracle, scenarios, frames | emulated. The original count stays |
| persistence | unaffected |

## 171. Items on the field of a dungeon battle come back to the player (issue 673)

**Original.** `TDungeon.SetupCombat` gives the prisoners to the battle as its item list. When the battle map closes, each item that is left on the field gets the unit list of the prisoners as its owner, where an item has no place. No player finds such an item again.

**Port.** The items go to the item list of the prisoners (`PrisonersArmy.Items`).

- After a won battle, and after a search that meets no defenders, the items lie on the hex of the dungeon, as after a battle in the open.
- After any other result the items stay in the dungeon. The next tactical battle there lays them out on its field, as the battle at an item site does. The first of the two shipped dungeon maps has places for eight items and the second has none. There the items lie at the places of the defenders. Items share a place when there are more items than places. An empty list draws no random number.
- A loaded save registers the items. Where a won battle of an older version left items in a dungeon without prisoners, nobody can search that dungeon again, so the load puts the items on its hex. The save format is unchanged.

| layer | handling |
|---|---|
| product tests | `DungeonItems673Tests` plays tactical and fast battles in a dungeon of the installed game, won and lost, with more items than the field has places on both dungeon maps, a search without defenders, and a save with items with and without prisoners |
| oracle, scenarios, frames | unaffected. No compared run leaves an item in a dungeon |
| persistence | `PrisonersArmy.Items` keeps its id and its form. A save after a won battle has no such member |

## 172. The window of a node shows what the node gives (issue 673)

**Original.** `TProductionPlace.GetPower` gives a node 10 power and 5 more for each sphere pick of its owner, and nothing without a pick. The window of the node (`ListIncomeInfo`) leaves out the 10. It adds a row "Extra Power" of 25% for a node that produces nothing, and `GetPower` has no such part. Its header shows the 10 gold of `GetIncome`. A node has no income source, so nobody gets that gold. The shipped resources hold no gold value and no bonus for a node.

**Port.** The rows are the base of 10 and the part of the sphere picks, and they add up to `GetPower`. A node without power shows 0 for its sphere. `GetIncome` of a place with a magic sphere is 0. The rule itself is unchanged.

| layer | handling |
|---|---|
| product tests | `NodeWindow673Tests` compares the rows with `GetPower` for each node of an installed save and each owner, and pins the original rows and the 10 gold under emulation |
| oracle, scenarios, frames | emulated. The rows and `GetIncome` stay as in the original |
| persistence | unaffected |

## 164. The event queue waits for the end of a battle (issue 670)

**Original.** A tactical battle hides every window (`HideWindows`, `AoWWinMan.pas` 484). A window of the event queue that closes reports its log done, whoever closed it. So a battle that starts while the window is open drops the event unread, and the queue (`ExecuteNextEventLog`, `AoWHSMap.PAS` 1928) opens the next window over the battle. When the hidden window is "Do you want to save this game?", `TPlayerControl.SaveGameOnExitCallback` (`PlayerC.PAS` 326) knows only Yes, No and Cancel. The exit callback stays set, and Load, Quit and the window close then do nothing. `ExitNetworkGameCallback` (`PlayerC.PAS` 372) clears the callback for no answer at all.

**Port.** `StrategicMap.BattleEvents.cs` holds the queue from the moment the battle map is installed to the last step of `DestroyCombat`. New events join the queue. The other entries keep their order.

- A log whose window the battle closes keeps its place, its callback does not run, and the window opens again after the battle. A new-turn window is the exception (`EventLog.ReopensAfterBattle`): it says whose turn it is and its callback seats the player, so it counts as closed.
- An entry that waited opens only while it is due (`EventLog.IsDueAfterBattle`). A hero offer needs a hero who is still independent and willing. A party or a city that offers to join needs its units. An upgrade needs a hero with a pending upgrade. A proposal needs a sender who still plays. An entry that is not due is completed without a window, with its callback. "X is defeated" always opens.
- In hot seat and by e-mail "your turn continues" opens before the entries that waited, because it seats their player. An entry of a player who is not seated after the battle is completed, and the logbook shows it at the start of that player's next turn.
- An entry of a player who fell while it waited is completed without a window (section 167).
- A lost connection, its save question, and the tutorial text about tactical combat open over the battle (`EventLog.ShowsDuringBattle`).
- A map that closes during the battle opens no window.

A question that closes without an answer counts as Cancel in both exit callbacks. A fast battle has no map of its own and does not hold the queue.

With `GateSwitches.EmulateOriginalBugs` the queue runs on during the battle and a hidden window counts as closed.

| layer | handling |
|---|---|
| product tests | `EventWindowBattle670Tests` plays battles in the whole game: three events before and in battles that follow each other, a lost connection and the tutorial text over the battle, a new-turn window, a fast battle, the load question with Load, Quit and the window close after it, a hero offer, an upgrade, a proposal and a defeat with and without their reason, hot seat and e-mail, the attack of a computer player in hot seat, a simultaneous game with a player who falls in the battle, a map that closes during the battle, and the emulation |
| oracle, scenarios, frames | emulated. The queue does not pause the computer players or the tokens, so the order of token events is the same with and without the emulation |
| persistence | unaffected. The queue is not stored |

## 165. A battle that ends with nobody seated leaves the turn window open (issue 680)

**Original.** In hot seat and by e-mail nobody is seated while the window that gives the turn to the next player is open. A token that still moves, such as an army of a computer player, starts a battle behind it. At the end of the battle `TTurnPlayerControl` announces "X is moving" in the same dialog (`ShowNewTurn`, `AoWNewTurnDialog.pas` 69). The call overwrites the callback of the open window, and that callback seats the player. The new window does not close on a key, so nobody sits down and the game stands still. Before that, the end of the battle map reads the seated player (`aowCombatMapEvents`) and reports an exception, because there is none.

**Port.**

- "X is moving" does not replace a window that gives the turn to the same player X (`NewTurnDialog.KeepsOpenTurn`). The key then seats X.
- After the battle the queue does not add "your turn continues" while a window that gives the turn to the same player is open (`QueueTurnContinues`).
- The end of the battle map treats an empty seat as a player without the single-process mode.
- Any other log that takes the dialog reports the first one (section 168).

With `GateSwitches.EmulateOriginalBugs` the dialog and the queue do as the original.

| layer | handling |
|---|---|
| product tests | `EventWindowLock680Tests.ABattleThatEndsWithNobodySeatedKeepsTheTurnWindow`, hot seat and e-mail, with and without waiting events, with battles that end before and after their first round |
| oracle, scenarios, frames | emulated. No recorded game has a battle with an empty seat |
| persistence | unaffected |

## 166. A window that fails gives the event queue back (issue 680)

**Original.** `ExecuteNextEventLog` (`AoWHSMap.PAS` 1928) takes the lock of the computer players, and only the window gives it back. The map control catches an exception of the window and shows a message. The log then has no window, nobody reports it done, and the queue and the computer players wait for the rest of the game. A log without a renderer has the same effect. A callback that raises an exception skips the unlock. A window that reports its log done twice gives the lock back twice, and the queue opens the next window over the open one.

**Port.** Each showing of an entry has its own token (`EventLogShowing`). The first report of a showing completes the entry and gives the lock back once. Every later report of that showing has no effect, also after the queue moved on.

- The map control marks a log whose handler raised an exception. The queue then reports it done: its callback runs and the next entry opens. An immediate log gets the same answer.
- A log without a renderer is reported done at once.
- A window that is half open when its handler fails closes, because it cannot draw what it shows (`MapEvents.TheMapExecuteEventLog`). Windows that were open before stay.
- A callback that raises an exception still gives the lock back (`CompleteEventLog`, `ExecuteEventLogDone`). The exception goes on to the caller, and the message appears as before.
- The first failure is the one that is reported. A callback or a hiding window that fails while an exception is on its way goes to `openaow.log` (`TeardownSequence.RunRelease`).

With `GateSwitches.EmulateOriginalBugs` a failed window reports nothing and each report counts.

| layer | handling |
|---|---|
| product tests | `EventWindowLock680Tests.AWindowThatFailsLetsTheQueueGoOn`: no window, no renderer, a window that is half open, a callback that fails, the same after a battle, three reports, a late report of an old window, an immediate log. `AFailingCallbackDoesNotHideTheFailureBeforeIt`: a window and a callback that fail together |
| oracle, scenarios, frames | emulated. Without a failure the order and the lock count are the same with and without the emulation |
| persistence | unaffected |

## 167. A player who falls in a battle sees the defeat first (issue 680)

**Original.** The windows of the queue open over the battle, so this case does not arise. In the port the queue waits for the battle (section 164). A player who loses the last leader in it read the older events, and answered offers, before "You are defeated".

**Port.** An entry that waited is not due when its player was in the game when it joined the queue and is out of it now (`StrategicMap.IsStillDue`). It is completed without a window, with its callback. The defeat screen and a new-turn window always open. A player who fell earlier and watches the game still gets the later messages.

| layer | handling |
|---|---|
| product tests | `EventWindowDialog680Tests.APlayerWhoFallsSeesTheDefeatFirst`, with a player who watches |
| oracle, scenarios, frames | emulated. The queue does not wait |
| persistence | unaffected |

## 168. A second event in an open window closes the first one (issue 680)

**Original.** Most dialogs for events store the log and its callback in two fields and overwrite them on the next call. When the dialog is open for one log and gets another, the callback of the first never runs. Five dialogs (arena, army event, hero information, fast battle, relations) raise an assertion error in this case, and the callback of the second log never runs. For an entry of the queue that means the lock stays, as in section 166. The queue shows one entry at a time, so the second log comes from outside it: an immediate log (a request to an arriving army, a revived hero, an out-of-sync message) or the "X is moving" window. `Help` and the tutorial window call `FinishDialog` first and are right.

**Port.** The other dialogs do the same as `Help`: `EventWindows.CloseForNextLog` closes the window as if the player closed it. The first log is reported done, and then the window opens for the second. An offer that is closed this way is not answered, as with the Escape key. A combat question that closes without a click answers as a fight of the preselected kind, as in the original.

| dialog | handling |
|---|---|
| `ArenaDialog`, `ArmyEventDialog`, `ArmyInfoDialog`, `CityJoinDialog`, `CityRebelDialog`, `CombatChoice`, `FastBattleWindow`, `FileDialogWindow` (save), `HeroInfoDialog`, `HeroJoinDialog`, `HeroUpgradeDialog`, `ItemsFoundDialog`, `MessageDialog`, `MessageReceiveDialog`, `PartyJoinDialog`, `PasswordDialog`, `RelationWindow`, `SendEmailGameDialog`, `SmtpDialog`, `SpellBook` (research, researched), `WizardsTowerDialog`, `WorldMap` (book) | closes the first log |
| `NewTurnDialog` | closes the first log, except in the case of section 165 |
| `HelpWindow`, `TutorialWindow` (tutorial, flag) | unaffected, the original closes the first log |
| `MagicWindow` (out of mana, acknowledge) | unaffected, reports at once |
| city production, production place | unaffected, always immediate and without a callback |
| `PyreScreen` and the results | unaffected, only the queue opens them |

With `GateSwitches.EmulateOriginalBugs` the callback of the first log is lost.

| layer | handling |
|---|---|
| product tests | `EventWindowDialog680Tests.ALogThatTakesAnOpenWindowReportsTheFirstOne` opens each kind of log twice and counts the reports, `TheEmulationKeepsTheLocksOfTheOriginal` |
| oracle, scenarios, frames | emulated |
| persistence | unaffected |

## 190. A finished order leaves no price for a later refund (issue 677)

**Original.** `ProductionDone` (`Structur.PAS` 793) moves a repeating order to the end or frees the finished head, then starts the next order or sets the control idle. It leaves the gold and the mana in the settings. A cancel pays `Round(TurnsLeft * Gold / TurnsTotal)` while the control is producing and the total is not 0 (`CancelProductionReturnGold`, 261). After a finish the turns left are 0. A following order that starts while the control is still producing runs that cancel, pays nothing and clears the settings. A following order that cannot start leaves the control waiting and leaves the old gold. An empty queue sets the control idle and leaves the old gold. A later cancel of an order that writes no gold of its own then pays the old gold back. The gold goes to the owner of the city, so a new owner and a computer player receive it too. An upgrade and a wall write their price when they start. A unit and a research write their price and clear it when they finish. Trade, migration and loot write no price of their own. Loot writes 0. The repeat box stays on when the finished order is not itself a repeating one.

**Port.** `ProductionControl.ProductionDone` clears the settings when the following order does not start, and when the queue is empty. A following order that starts still clears them in the cancel, and that cancel pays nothing because the turns left are already 0. The clear of an idle finish runs at that point, so a migration or a loot that is still producing keeps the relation its own cancel pays. Gold upkeep and mana upkeep stay. The repeat box stays as the finish left it. A running order that a capture keeps still refunds its own remainder.

Trade and migration write gold 0 and mana 0 when they start. An upgrade, a wall and loot write mana 0 when they start. Loot already writes gold 0. A unit and a research already write their own gold and mana. An unknown id never starts, so it writes nothing. Trade, migration and loot write gold 0 and mana 0 again in `Cancel`, before the refund is read. A trade, a migration or a looting that was already running in an older save then pays none of the stored price back. The relation a cancelled migration or looting pays stays as it was. An idle control loaded from an older save keeps its old gold until such an order starts, and that start replaces the old price with 0, so the cancel pays none of it back. The gold still goes to the owner of the city. Gold upkeep, mana upkeep and the group id are not a refund, and these orders leave them. An upgrade and a wall do not write in `Cancel`. They refund the gold they wrote when they started, and the mana the settings hold.

With `GateSwitches.EmulateOriginalBugs` the finish leaves the gold in the settings. Trade and migration leave the stored gold and the stored mana when they start and when they are cancelled. An upgrade, a wall and loot leave the stored mana when they start. Loot leaves the stored gold and the stored mana when it is cancelled. A later cancel pays that stored price back.

| layer | handling |
|---|---|
| product tests | `Issue677RefundTests` reads the gold before and after the three plays of the issue. Merchandise deleted after a finished upgrade stays at the gold the upgrade left. The first trade button, a delete of the queue and then a unit stay at that gold until the unit pays its own price. A migration cancelled after the upgrade stays at that gold. The same class reads a finished upgrade, a finished wall, a trade after an upgrade, the repeat box, a looped trade, a follower that cannot start, a trade queued behind a running upgrade, the new owner, a computer player's delete, each kind cancelled in the same turn, a running upgrade replaced in the same turn, an upgrade and a wall cancelled after one turn, a finished research, a unit order cancelled in the same turn, and loot. An idle control that still holds 250 gold pays nothing back for merchandise, the first trade button or a migration, for a person and for a computer player. An idle control that holds 80 mana pays nothing back for an upgrade, a wall or loot. A running trade, a running migration and a running loot that hold 60 gold and 40 mana pay nothing back. A loot cancelled at once ends at the relation it had before the order, with the gold and the mana unchanged. A loot cancelled with turns left below the total ends 10 below that relation and pays no gold. The emulating facts pay the stored price back |
| oracle, scenarios, frames | emulated. A compared run that finishes an order and later refunds keeps the original gold. A compared run that starts a trade, a migration, an upgrade, a wall or loot on a stored price keeps the original refund. A compared run that cancels a trade, a migration or a loot that is already running on a stored price keeps the original refund |
| persistence | emulated. The settings gold and mana are stored with the production control. A finish stores 0 unless the switch is on. A running trade or migration stores gold 0 and mana 0 unless the switch is on. A running upgrade, wall or loot stores mana 0 unless the switch is on. A cancel of a running trade, migration or loot pays none of the stored price into the player's gold or mana, unless the switch is on |

## 191. The day of the last e-mail turn is stored with the local game (issue 677)

**Original.** `TEmailGame.ReadWrite` (`Diplomacy.pas` 2464) writes the name, the two ids, the address and the security id (`$14` to `$18`). It does not write `FLastDay`. The day lives only in memory (`intf_P5_04.inc`). A restart loads the record with the day at 0. An older turn file then passes the day check and overwrites the incoming file.

**Port.** `EmailGame.PersistFields` stores `LastDay` as property id 25. That id is the next free id of this class, and the class inherits no properties, so the id is free. The fallback is 0, and a day of 0 is left out of the file. A file from before the member has no day and loads as 0. The format version stays 12.

With `GateSwitches.EmulateOriginalBugs` a save leaves the day out, and a load skips a day that is present. A PBEM turn keeps the map day in memory. A compared save then matches the original file, which has no day.

| layer | handling |
|---|---|
| product tests | `Issue677EmailTests.AStoredLastDayLoadsWithTheLocalGame` reads a stored day. `AnAbsentLastDayLoadsAsZero` reads a file that has no day. `EmulatingASaveLeavesTheDayOut` reads a day of 5 left out of the file, and a load of that stored day under the switch. The file tests write under the engine fixture |
| oracle, scenarios, frames | emulated. A PBEM resumption leaves the day out, so the compared file matches the original |
| persistence | one optional member, property id 25, on `EmailGame`. The format version stays 12. With the switch on the member is omitted, and a present member is skipped |

## 192. A failed e-mail save leaves the player in the turn (issue 677)

**Original.** `EndTurnGameSavedCallBack` (`PlayerC.PAS` 1036) sets the e-mail status to turn done and clears playing, then writes the file, all inside one `try`. A failed write shows "Could not save" and asks for the turn again, and the status stays turn done. Leaving the game saves only while the status is playing, so that turn file is never written. The same `try` holds the saved message and `EndTurn`, so a failure after a successful write is also reported as "Could not save". The game-file path (`EndTurn`, 1079) sets the status the same way and, on a failed write, ends the e-mail game.

**Port.** Both paths set the status before the write, so a file that was written still contains turn done. The write is the only call inside the `try`. A throw from the write puts the previous status back and shows "Could not save". The named-file path then asks for the turn again. The game-file path shows the warning and stays in the game, so the player can end the turn again. The saved message and `EndTurn` run only after the write has returned, outside the `try`. An empty file name changes nothing and asks again.

There is no emulation switch. A file that was written has the status the original stores. A failed write is not a compared run.

| layer | handling |
|---|---|
| product tests | `Issue677EmailTests.AFailedNamedSaveLeavesThePlayerPlayingAndAsksAgain` reads the status and the question after a named save that throws. `AFailedGameFileSaveLeavesThePlayerPlaying` reads the status after a game-file save that throws, and the game stays open. `AnEmptySaveNameAsksAgainAndLeavesThePlayerPlaying` reads an empty name. `AGameFileEndTurnWritesTurnDone` and `ANamedEndTurnWritesTurnDone` read the written file and find turn done, with playing clear |
| oracle, scenarios, frames | unaffected. A compared run writes the file, and the stored status matches the original |
| persistence | unaffected. The status of a written file is the one the original stores |

## 193. "X produced at Y" is written when the unit is placed (issue 677)

**Original.** `TCityProductionControl.UnitProduced` (`City.pas` 653) and `TProductionPlaceControl.UnitProduced` (`PrdPlace.pas` 184) try to place the unit and then always add a log line. The text is `XProducedAtYRStr` (`intf_P1_01.inc` 620), `%0:s produced at %1:s`. The line is written when the place returns nothing. The order stays at 0 turns and each later day tries again and writes the line again. The only "no location" string in the game is `NoSummonLocationFoundRStr` (`intf_P1_01.inc` 223), and that string belongs to a summon.

**Port.** Both controls write the line only when the place returns a unit. A day with no room writes nothing, and a later day with no room writes nothing. The order still stays and the next day tries again. No new string was added.

With `GateSwitches.EmulateOriginalBugs` the line is written when the place returns nothing, because the event log is compared.

| layer | handling |
|---|---|
| product tests | `Issue677ProductionLogTests` reads a city and a production place. With room, each writes one line. With no room, each writes nothing, and the emulating facts write the line |
| oracle, scenarios, frames | emulated. A compared run that produces a unit with no room keeps the original line |
| persistence | emulated. The event log is stored with the player |

## 194. A click on a Migrate order shows that race (issue 675)

**Original.** `QueueLBChange` (`AoWCityScreen.pas` 1022) calls `SelectAction`. For Migrate, `SelectAction` calls `SelectMigration(0)` (687). The turns and the relation text then name the first race in the list. `SetMode(2)` clears the list highlight and leaves those two labels. The button becomes Delete.

**Port.** After `SelectAction`, a queue click on a Migrate order chooses the list row whose race is the race of the order. `SelectMigration` writes the turns and the relation text of that race. `SetMode(2)` then clears the highlight and the held race and leaves the labels. The button becomes Delete, as before. `SelectAction` itself still chooses the first race on a call that is not a rebuild (section 160).

With `GateSwitches.EmulateOriginalBugs` the click leaves the first race, which is the choice `SelectAction` made.

`UpdateInfo` is unchanged here. A run of the whole method keeps the held race, as section 160 describes.

| layer | handling |
|---|---|
| product tests | `Issue675CityScreenTests.AClickOnAMigrateOrderChoosesThatRace` reads the turns of the order's race and the Delete button. `EmulatingAClickOnAMigrateOrderChoosesTheFirstRace` reads the first race. `UpdateInfoKeepsTheHeldMigrationRace` runs the whole `CityScreen.UpdateInfo` and reads the held race |
| oracle, scenarios, frames | emulated. The switch keeps the first race. No compared run clicks a Migrate order in the queue |
| persistence | unaffected. The highlight and the labels are not stored |

## 195. Check E-mail remembers a file that is no turn (issue 669)

**Original.** `TPOP3Dlg.CheckAttachments` (`AoWPOP3Dlg.pas` 87) lists `*.asg` on every poll. A file it can open for reading and writing, share mode 0, is copied into `EmailIn`, and `ValidateIncommingGame` (`Diplomacy.pas` 2576) reads that copy. An empty destination deletes the copy and leaves the attachment where it was. The next poll copies it again. A file another program still has open is skipped for that poll, because the exclusive open fails.

**Port.** A file whose destination is empty is not copied. The poll opens the file for reading and writing and shares reading (`FileShare.Read`), so another reader can open it and a writer cannot. The check uses the bytes from that open and does not open the file again. The poll remembers the path in Unicode form C, the length, and the time of the last change. The path compare is ordinal, so two names that differ only in case stay two files when the listing returns both. The file service returns one of them, the ordinal-first stored name, whether the volume keeps both spellings or folds them to one file. A change to the spelling the listing left out does not change the remembered stamp. A later poll skips the file while the length and the time are equal to the remembered stamp. A missing listing drops the memory for the names that are gone. The memory is not written to a file. `ResetSearch` clears it, so opening the window again reads each file once more. A read that fails, for any reason, is not remembered. A file is remembered only when the read returns the listed length, the last-change time after the handle closes is the listed time, and those bytes are not a turn this game takes for a reason in the file. A file that is still being written is read again on the next poll. A listed size that is negative, or larger than 128 MiB, is not allocated and is not remembered, and the poll goes on to the next file. A turn addressed to another player, and a turn whose day is not past the day stored for that game, is remembered together with the local address and the stored games. The next poll reads it again when that text changes. A turn the game takes still moves, in the order the listing returns, from the bytes already read, and the first look at a file still reads it on that poll.

There is no emulation switch. A compared run does not poll a folder of files that are no turn. A turn the game takes still moves to the same name.

| layer | handling |
|---|---|
| product tests | `PbemCheckEmailTests.AFileThatIsNoTurnIsSkippedUntilItsLengthOrLastChangeChanges` reads a file that is no turn, skips it on the next poll, reads it again after `ResetSearch`, and reads it again after a same-length replacement. `ResetSearchReadsARememberedNonTurnAgain` reads a remembered file again after `ResetSearch`. `AWindowsShareNoneLockOnTheSecondOpenDoesNotKeepTheTurn` takes a turn from the one read while a real `FileShare.None` handle is armed for a second open. On Windows that handle blocks a second open. On Linux and macOS the same handle is taken, and the turn is still taken from the one read. `AListedFileOfTwoGigabytesDoesNotEndThePoll` lists a size of `int.MinValue` and still reads the next file. `AClockThatGoesBackIsReadAgain` reads a file whose last-change time moves backward. `AMissingAttachmentFolderIsSkippedAndTheFileIsReadWhenItReturns` reads an empty listing and then the file again. `AFileStillBeingWrittenIsNotRemembered` reads the file on both polls. `TwoNamesThatDifferOnlyInCaseStaySeparate` keeps the two names apart when the file service lists both. `AListingFoldsCaseTwinsToTheOrdinalFirstName` reads the one name the listing keeps, leaves the other name unread when its time changes, and reads the listed name again when that name's time changes. `ANewLastChangeTimeOrANewLengthReadsTheFileAgain` reads one file again after a new last-change time and after new content of another length. `ATurnOfAnotherPlayerIsReadAgainWhenTheAddressChanges` and `ATurnThatIsNotDueYetIsReadAgainWhenTheDayChanges` skip until the game changes, then move the file. `AChangedFileAtARefusedNameStagesOnTheNextPoll` reads a refused name that was replaced with a file that is no turn, and does not stage it. `PbemDialogTests.CheckEmailScansAndRefusesAFileThatIsNoTurnFile` opens the file, leaves it in place, writes no staged copy, and does not open it on the next poll. `UIConstructionTests.ConstructorStateOwnerObservationAndTeardownMatchBaseCommit` records `Pop3Dialog._notTurns` on the constructed dialog |
| oracle, scenarios, frames | unaffected. No compared run polls a folder of files that are no turn |
| persistence | unaffected. The memory lives on the dialog and is not stored |

## 210. Every way out of the question for the kind of a battle lets the game go on (issue 624)

**Original.** An attack of a network game asks one human for the kind of the battle: the attacker, or the defender of an attack by a computer player. Every PC stops the turn timer and the computer players and gives the control to this player (`TArmyCombatMoveTE.SetupCombat`, `MoveT.PAS`). The answer sends a `TCombatFlowControlTE` that starts both again. In classic turns "Cancel" sends nothing (`MoveT.PAS` 2586 to 2595). The timer and the computer players then stand still for the rest of the game. The same happens when the player who decides leaves the game, when the turn ends before the answer, when the window fails to open, and when a second attack drops the answer of the first one. A save while the window is open starts the timer before the answer.

**Port.** `StrategicMap` holds at most one open request. `OpenCombatRequest` stops the timer and the computer players for the first request, and a second request takes its place. `CloseCombatRequest` starts both again and does nothing without an open request. It runs for the answer, which "Cancel" now sends in classic turns too and which a window that fails to open sends as well. It also runs when the player who decides leaves the game (`TerminatePlayerTokenEvent`) and when the turn of this player ends. All of them are events that every PC runs, so the PCs stay equal. In classic turns the control goes back to the attacker. `EnableTurnTimer` does nothing while a request is open.

Limit: when two questions are open at once, the first answer starts the computer players and the timer, although the second question still waits.

| layer | handling |
|---|---|
| product tests | `NetworkCombatRequest624Tests` has one test for each way: each answer, Cancel, an answer that comes twice, a window that fails, the player who leaves, the end of the turn, a second attack, two windows, a save and the next map. After each one a computer player acts |
| oracle, scenarios, frames | not emulated. No compared run has a network game |
| persistence | unaffected. The request is not stored, and a map that a load installs has no open request |

## 211. Anarchy refuses a city without an owner (issue 679)

**Original.** Anarchy takes every enemy city as a target except those of the independent player (`CitySpells.pas` 867). A city has no owner while armies of two players stand in it, and after Animate Ruins until an army enters it. The spell then writes to the logbook of the owner, which no player has. The port threw there, and the cast ended with an error message.

**Port.** `Anarchy.ValidTargetCity` refuses a city without an owner. Town Quake and Animate Ruins do not read the owner and stay as they are. Every other city spell takes cities of the caster or of a named player only.

| layer | handling |
|---|---|
| product tests | `CitySpellWithoutOwnerTests` offers such a city to each city spell and starts the cast of those that take it |
| oracle, scenarios, frames | not emulated. No compared run casts Anarchy on such a city |
| persistence | unaffected |

## 212. A turn timer that stands still loses no time (issue 624)

**Original.** `DisableTurnTimer` (`AoWHSMap.PAS` 3090) subtracts the time since the start of the timer. A timer that stands still has the start `-1`, so the second stop subtracts the time since the start of the PC. The rest of the turn time is then gone. A save stops the timer, so a save while it stands still does this.

**Port.** `StrategicMap.DisableTurnTimer` does nothing when the timer stands still. With `GateSwitches.EmulateOriginalBugs` it subtracts as the original does.

| layer | handling |
|---|---|
| product tests | `NetworkCombatRequest624Tests.ATimerThatIsStoppedTwiceLosesNoTime` with and without the switch |
| oracle, scenarios, frames | emulated. A save stores the time that is left, also in a game without a turn time |
| persistence | the format is unchanged. A game without a turn time now stores the time as it was |

## 213. A battle that fails leaves the map (issue 624)

**Original.** `ExecuteCombat` creates the battle, runs it and destroys it. An exception in between skips the end, and the token executor only shows a message. The battle stays on the map, so each later battle stops with "Combat already created". The attacker keeps the mark of a moving army. The search of an exploration site has the same gap.

**Port.** `ArmyCombatMoveTokenEvent.ExecuteCombat` and `ExplorationSite.ExecuteSearch` end a failed battle with `StrategicMap.EndFailedCombat` and pass the exception on. The message stays. `EndFailedCombat` runs `DestroyCombat`, which ends the battle, puts the units back and takes the battle off the map. The attacker stops on its hex. A failure of this end or of the stop only goes to the log, so the message names the first failure. "Combat already created" does not come again.

Section 260 has the units and the armies after a failure.

| layer | handling |
|---|---|
| product tests | `FailedBattle624Tests` lets a unit of either side throw once while the battle is set up, in the fight and at the first step after it, and runs the next battle. It also has an attacker that cannot stop. `FailedBattleEnd685Tests` has the later failures (section 260). `MapSlotTeardownTests` has the search of a site, fast and tactical |
| oracle, scenarios, frames | unaffected. No compared run has a battle that fails |
| persistence | unaffected |

## 180. A storm gives the event windows back however it ends (issue 676)

**Original.** `TStorm.InitializeStorm` (`Storms.pas` 219) holds the event windows back and `FinalizeStorm` (231) lets them open again. The event of the spell and the event of the altar call `FinalizeStorm` only after the last frame. The token executer catches a failure inside an event, shows a message and goes on (`Network/NetworkE.pas` 1444). A storm that fails on its way then stays on the map as a still picture, and no event window opens for the rest of the game. A map that closes during a storm also leaves the storm: the image library of an ice, death, divine or lightning storm keeps one link too many.

A storm that kills its caster ends in the original too. A dead hero stays registered (section 141), so the event finds him on its next run.

**Port.** The storm remembers the map that waits for it. `Storm.FinalizeStorm` gives the lock back once and lets go of the images, and `Storm.Dispose` calls it for a storm that did not reach its last frame. `StormSpellTokenEvent` and `Altar` dispose of the storm when a run fails, and the failure goes on to the executor as before. A map that closes disposes of the storm on it, and no event window opens on that map any more. An image library stays loaded from its first use to the end of the engine and counts no links (issue 334), so no storm leaves one too many.

No save stores a storm, in the original and in the port. A save from a game with a storm that stayed loads without it.

| layer | handling |
|---|---|
| product tests | `StormLifecycle676Tests` plays the whole game with a display that shows nothing. `AStormThatFailsGivesTheWindowsBack` and `AMapThatClosesInAStormGivesTheImagesBack` failed before the change. `AFireStormThatKillsItsCasterEnds`, `AStormThatKillsTheLeaderOfItsCasterEnds`, `ALeaderWhoDiesOfHisOwnStormEndsTheGame` and `ASaveWithAStormOnTheMapLoadsWithoutIt` passed before it too |
| oracle, scenarios, frames | unaffected. No compared run has a storm that fails or a map that closes in a storm, so there is no emulation |
| persistence | unaffected. A storm is not stored |

## 181. A choice of a target does not touch the storm that runs (issue 676)

**Original.** An altar keeps one storm field (`Altar.pas` 21) for two things: the storm that runs, and the storm whose hexes the choice of a target shows. In a simultaneous game the event of the altar waits while another player moves, and `Target` (164) opens a second choice in that time. The event then puts its storm into the same field. The end of the second choice frees it (`OnTargetSelectionChange`, 128): the mana is spent, the altar starts to charge, no damage happens, and no event window opens for the rest of the game. When the mana is gone before the event runs, the event finds the storm of the choice in the field, runs it without a start and fails with an error message.

A click that the altar or a storm spell refuses, because an event of the player still waits, also removes the handler of the choice. The target cursor stays, and every later click does nothing until a right click ends the choice.

**Port.** `Altar` has `_runningStorm` and `_previewStorm`. The choice shows and ends only the second one, and `Target` opens no choice while either exists. A refused click leaves the choice as it was, for the altar and for the storm spells, as the city spells do in the original. The next click counts.

The price of an altar falls with its charge, and a storm takes the charge. A choice that opened at a lower price than the altar has after the start of its storm closes at that start. A choice that showed a price of 0 thus never costs the 500 mana of an empty altar. A choice that opened at the price that the altar has after that start stays open.

| layer | handling |
|---|---|
| product tests | `StormAltar676Tests` has six tests in a simultaneous game, and each failed before the change: `ACancelledSecondTargetLeavesTheStormOfTheAltar`, `AFreeChoiceOfTheAltarClosesWhenItsStormStarts`, `ASecondTargetOfTheAltarLeavesTheStorm`, `AnAltarThatCannotPayLeavesItsNextTarget`, `ARefusedTargetOfTheAltarKeepsTheChoice` and `ARefusedTargetOfASpellKeepsTheChoice` |
| oracle, scenarios, frames | unaffected. No compared run opens a second choice, so there is no emulation |
| persistence | unaffected. Neither storm is stored |

## 182. An event that ends early gives back what it holds (issue 676)

**Original.** Five more events hold something from one frame to the next, and only their last step gives it back. The executer drops an event that fails without that step.

- An army that moves has a mark that hides it from the other armies on its hex (`GetNoneMovingArmyHS`). When a frame of the move fails, the army keeps the mark, and the next army on its hex does not join it. Units that leave an army are a second army on the same hex from the first frame of the move, and only `FinishMove` joins the two again when the move ends there.
- Tremors and the insect swarm play a looped sound in battle. A battle that closes before their last step leaves the sound on.
- The tornado, the vortex and the healing showers keep one picture on the map. When their event fails, the picture stays until the map closes.

**Port.** `MoveArmyTokenEvent.Execute` takes the mark and the movement from the army when a frame fails, and then calls `FinishMove`, as after every other move. Section 220 has the rule for an army that cannot join the other one. The failure goes on to the executor, also when the army is gone. `CombatAbilityRangedTokenEvent.Dispose` ends the sound, and `Dispose` of the three spell events ends the picture.

| layer | handling |
|---|---|
| product tests | `StormMoveFailure676Tests.AMoveThatFailsFreesItsArmy`, `AMoveThatFailsJoinsItsSplitArmyAgain`, `AMoveThatFailsWithoutItsArmyKeepsItsError`, and `StormResource676Tests.ABattleSpellThatIsClosedStopsItsLoopedSound` and `ASpellThatIsDroppedTakesItsPicture` failed before the change |
| oracle, scenarios, frames | unaffected. No compared run has an event that fails, and none closes a battle in an effect |
| persistence | unaffected. A load already clears the mark of a moving army |

## 183. No save stores a Town Quake (issue 676)

**Original.** `TTownQuake` puts a mode on the city at its first frame and takes it away at frame 50, and the city shakes in between. `TCity` stores its modes. The normal save waits for the end of the spell, but the save at the exit of the game does not. A city from such a save shakes until another Town Quake on it ends.

**Port.** The quake is a passing mode. `City.PersistFields` leaves it out of a save and takes it out at a load, so an older save with it, from the original or from the port, loads with the city at rest. The other modes stay. The format has no new version. The spell itself does not go on after the load, as before: the event is not stored.

| layer | handling |
|---|---|
| product tests | `StormResource676Tests.ASaveInATownQuakeLoadsWithTheCityAtRest` saves and loads in the quake and loads a city that has the mode stored. It failed before the change |
| oracle, scenarios, frames | unaffected. No compared save is made in a quake, so there is no emulation |
| persistence | the mode is absent from every new save, in the own and in the original format |

## 220. One army on a hex (issue 682)

**Original.** A unit that changes sides in a quick battle in the open is placed on the hex of the battle as an army. The winners move in after a victory without the test of an ordinary move (`TArmyCombatMoveTE.ExecuteCombat`). When both do not fit in one army, the end of the move (`TMoveArmyTE.FinishMove`) ignores the refusal and two armies stand on the hex. The next load keeps the one that the hex shows and frees the other with its units (`TArmyHS.Activate`). When the unit belongs to an ally of the attacker, the end of the move gives it to the attacker. An army can also cross the hex of an ally or of a full army of its own player. When the move fails there (section 182), it takes the units of the ally, or two armies stay on the hex. The Town Gate spell has a loss of its own. A part of an army that goes through the gate to a hex with an army of the same player is placed as a second army, the map refuses it, and the units are gone.

**Port.** No army is lost to another one on its hex, and no hex keeps two armies, with one exception. When an army can stand on no hex of its path and the level has no free hex within 30 hexes, both armies stay on the hex. A load keeps both and tries again.

- After a victory the winners move in when nobody stands on the hex. When an army stands there, the test of an ordinary move decides. Winners that do not fit, or that find the unit of an ally, stay on the hex from which they attacked. That is the rule of the tactical battle, which orders an ordinary move after a victory.
- The end of a move joins an army only when it belongs to the same player and takes every unit. Otherwise the arriving army goes back along its path to the last hex where it can stand, if possible one without fire, poison or other ground that hurts it. A hex that hurts it is taken only when the path has no other one, and it hurts the army again. The army joins the rest of its units there. When it can stand on no hex of its path, it goes to the nearest free hex that does not hurt it. The move points of the way stay spent.
- No path attacks from the hex of an ally: its last hex before the enemy is a free one. `ArmyCombatMoveTokenEvent.CanMoveNext` also refuses such a battle. This is a guard, because `ExecuteCombat` takes every unit on the hex of the attacker into the battle.
- A loaded save with two armies on a hex keeps both. The army that the hex shows stays, and the other one goes to the nearest free hex. The start of a new map is unchanged.
- The save at the exit of the game does not wait for a move that runs. An army that stands on the hex of another one at that moment is the second army in the save. After the load, section 320 keeps an army that was not moving on the hex when the army the hex shows was moving and another army on it was not. Otherwise the army that the hex shows stays, and the other one stands on the nearest free hex.
- While an army crosses the hex of another one, the message about damage from a fire or from unholy ground shows the army that is hurt. The original asks the hex for its army, which can be the other one.
- An army can refuse a unit that its old army already gave up, when the test before the join was too weak (`Army.AddUnits`, `AddUnitSelection`, `ExecuteCombat`). The unit is gone, as in the original. The log gets a warning with the unit, the army, the player and the hex.
- The units that go through a Town Gate join the army at the target. The spell asks before that they fit.

| way to two armies on a hex | handling |
|---|---|
| a taken unit and the winners, quick battle | happened, the winners stay |
| a taken unit of an ally and the winners, quick battle | the attacker received the unit, the winners stay |
| the same two after a tactical battle | the test of an ordinary move was there. The move after a victory now also stops at the unit of an ally |
| a part of an army through a Town Gate | the units were lost, they join |
| the end of a move without room, or on the army of another player | happened after a failure, the arriving army goes back |
| a loaded save | both armies stay, on two hexes. Section 320 picks which one keeps the hex when one of them was moving |
| prisoners, a summon, an arriving or joining hero, production, rebels, deserters, negotiation, the units of a battle that go home | placed through `Troop.Place`, `ArmyHexSprite.Place` or `PlaceHex`, which join with a test or search a free hex |
| tornado and Warp Party | the target has no army |
| a retreat | the army does not move |
| network and e-mail play | the same events run on each computer |

| layer | handling |
|---|---|
| product tests | `OneArmyPerHex682Tests` fights quick and tactical battles with eight attackers and a taken defender, with a save and a load, with six attackers that fit, and with the taken unit of an ally. It opens a save with two armies on a hex in the port and under emulation, ends a move without room, shows the messages of damage of two armies on one hex, reads the warnings about refused units, and casts Town Gate with a part of an army. `StormMoveSave676Tests` leaves the game with a save in the middle of a move and loads it, and `ALoadedMoveLeavesTheRestingArmyOnTheHex` keeps the garrison on the town hex. `StormMoveFailure676Tests` fails a move on the hex of an ally, of an enemy, of an independent army and of a full army, with fire on the way back, with fire on every hex of the way back and with no way back. It tests the guard with an army that the test puts in the way |
| oracle, scenarios, frames | emulated |
| persistence | the format is unchanged. The load of a save with two armies on a hex differs as described |

## 221. The items of a hero that dies without a place (issue 682)

**Original.** `THero.Killed` drops the items at the place of the hero. A hero that Decay ends after a battle is on no map, and neither is a hero below deck when the ship sinks in a tactical battle. The items stay with the dead hero and nobody finds them.

**Port.** The items that a hero of a battle still holds after its death go where the items of the battlefield go: on the hex of the battle, or to the list of an exploration site. A won dungeon gives that list to the hex.

| layer | handling |
|---|---|
| product tests | `HeroItems682Tests` has Decay after a quick and a tactical battle, a sunk ship in both, and the list of a site |
| oracle, scenarios, frames | emulated |
| persistence | unaffected |

## 222. The stay of siege shooters counts the rounds of the battle (issue 681)

**Port only.** Section 7 lets a shooter of a computer player stay at a wall for three rounds without damage. The count read the round of the battle map, which advances when the first attacking player starts a turn. When all units of that player are gone and an ally fights on, that counter stops and the stay never ended. The count now reads the round of the battle. Both counters are equal while the first attacking player has units.

| layer | handling |
|---|---|
| product tests | `BattleRules681Tests.TheStayOfAnAlliedShooterEndsAfterThreeRoundsWithoutDamage` |
| oracle, scenarios, frames | unaffected. The stay is off under emulation |
| persistence | unaffected |

## 223. No battle window for a capture without defenders (issue 681)

**Original.** `TCombatEventLog.Execute` refuses the window for a battle without defenders. It reads a result in the logbook that nothing sets (`Combat2.pas` 497), so it never refuses. In an e-mail game that asks for the kind of battle, the owner of a captured structure sees the window of a battle in which nobody fought.

**Port.** The test reads the result of the final data, which the end of the battle sets. The entry in the logbook stays, and a click opens it. The unused member `CombatLogbook.CombatResult` is gone.

| layer | handling |
|---|---|
| product tests | `BattleRules681Tests.ACaptureWithoutDefendersOpensNoBattleWindowForTheOwner` reads each kind of connection in the port and under emulation |
| oracle, scenarios, frames | emulated |
| persistence | unaffected. The member was not stored |

## 224. An ally of the defender does not flee (issue 681)

**Original.** A unit that ends a move on a flee hex leaves the battle when it does not belong to the defending player (`CombatTE.pas` 316). The flee hexes light up for a selected unit by the same question (`FleeLoc.pas` 138). The move cost and the computer player ask for the side (`FleeLoc.pas` 120, `AoWTC.pas` 1987). So the player of an ally of the defender sees the flee hexes light up, and a unit that ends its move there leaves the battle.

**Port.** The move and the light ask for the side too. Only units on the side of the attacker flee, and the flee hexes light up only for them.

| layer | handling |
|---|---|
| product tests | `BattleRules681Tests.AnAllyOfTheDefenderThatEndsAMoveOnAFleeHexStays` and `FleeHexesLightUpForTheAttackerOnly` in the port and under emulation |
| oracle, scenarios, frames | emulated |
| persistence | unaffected |

## 260. A battle that fails loses no unit (issue 685)

**Original.** `TCombat.Finalize` puts the units back one after the other, and an exception stops the loop. Units that the battle still holds are freed with it. An army without units can stay on the map, and an army that failed in its update never updates again (section 261). The same gap is in every event that takes units out of one army and puts them into another one.

**Port.** The end of a battle runs in steps. A failure of one step does not stop the next one, and the first failure goes to the player. The later ones go to the log.

- `Battle.Deactivate`, `Battle.Finalize`, `Battle.Dispose` and `TacticalBattle.Deactivate` run every step.
- `Battle.UnitsReturn.cs` looks at the state after these steps. A living unit that is in no army on the map goes back to the hex that it came from, without a question to the unit. When an army of another player stands there, or for a unit that changed sides, it is the nearest hex with an army of its player that has room, or the nearest free hex. A hex never gets a second army (section 220). An empty army leaves the map.
- A death that failed halfway ends there. The unit does not come back, and the items of a hero lie where the items of the battlefield lie (section 221).
- A unit that Animate Dead or Recall Spirit raised for the battle, or that Decay ends after it, does not go back to the map. When the unit fails at this question, it goes back, because a living unit counts more.
- A player whose leader dies in these steps is out of the game, as after a death in the fight.
- The defenders of an exploration site go back to the site one by one, and one that fails does not stop the others.
- `Troop.SetOwner` finishes a move between two armies when the old army fails after it let the unit go. A unit that leaves for no army then has no army either, and does not name the old one. When the new army fails before it lists the unit, the unit goes back to the old one. `Army.TakeBack` lists the unit before it asks the unit for anything.
- An army whose unit fails while the army is activated stays on the map (`Army.Activate`, `ArmyHexSprite.MainPlace`). The original takes its sprite out of play, and the units are lost with it. The log has the failure.
- A split of an army that fails gives the units back: the start of a move, the winners that move in, a part of an army that goes through a Town Gate, and prisoners who leave their dungeon.

These steps run for the battle on the map only. The window of a quick battle shows copies of the units from the logbook, and nothing that happens to a copy changes the map. After a battle that ends well the steps find nothing to do, except for a leader with Decay. When the original cannot place a unit within 30 hexes it frees the unit, and the port returns it.

**Decay and a leader.** The original ends the game of a player whose leader died before it asks Decay (`TDecayAbility.CombatDone`) to end its units. A leader that dies through Decay after the battle leaves a player without a leader who plays on. In the port the game of this player ends.

| layer | handling |
|---|---|
| product tests | `FailedBattleEnd685Tests` lets a unit fail at each question of a small quick battle, on both sides, once, at each repeat of the same question and at every later question, with and without a unit that is dead before the failure. On the installed map it does the same for the end of a quick and of a tactical battle with a living and a dead hero with items, a taken unit and a dead unit. It checks the armies, the items, the locks, the message and the invariants, and the small world runs a second battle. Its other tests let a unit of one battle and a leader that dies at the end fail, and have a leader with Decay in a quick and a tactical battle. `BattleWindowCopies685Tests` and `EventWindowCopies685Tests.TheWindowOfAQuickBattleShowsItAndCloses` replay a battle that ends well, jump in it and close it, with a dead unit, a dead hero with items and a dead leader, and compare the whole map. `UnitMove685Tests` lets a unit fail between two armies and gives the units of a split back. `DungeonItems673Tests.TheItemsOfADeadHeroLieOnTheHexOfTheDungeonAfterAWonBattle` has the items of a hero that dies in a dungeon |
| oracle, scenarios, frames | unaffected. No compared run has a battle that fails, so the steps need no emulation. The end of a death that failed halfway, the return of a unit without a place, the end of the game after Decay and the army whose activation fails are off under emulation |
| persistence | unaffected |

## 261. An army that fails in an update gives its lock back (issue 685)

**Original.** `TArmy.Update` (`Army.PAS` 841) locks its own changes while it runs, and the start of a turn locks each army around its units. A failure in between keeps the lock. The army never updates again: its picture, its view and its upkeep stay as they are, and when its last unit leaves, the empty army stays on the map.

**Port.** `Army.Update` and the start of a turn (`Army.GuardWalk`) give the lock back when they fail. So does the new army of units that desert (`Army.MakeIndependent`). When it fails after it got its hex, it stays there and gets its orders. When the units fail before the new armies exist, they go back to their army. The event of a battle for the logbook gives its synchronized section back.

The step that takes an army without units off the map comes after the update. When the update fails at the moment the last unit leaves, the army leaves the map all the same, because no later update comes (issue 760). The army notes its new view and its new upkeep before the map and the player tell them. In the original a failure at that moment made the next update count the change twice.

The lock is not in a save, in the port and by the source of the original. A game of an older version with such an army is repaired when it is saved and loaded.

| layer | handling |
|---|---|
| product tests | `ArmyLock685Tests` lets a unit fail in an update, at the start of a turn and at each question while it deserts, and saves and loads an army with a lock. `EmptyArmy760Tests` takes the last unit out of an army in seven ways, with an update that works and with one that fails at the view, at the upkeep or at the report of the map |
| oracle, scenarios, frames | unaffected. No compared run has an update that fails, so there is no emulation |

## 230. The dice of a battle do not follow the pictures (issue 683)

**Original.** The event of a ranged attack draws the pause before each strike from the generator of the map (`CombatTE.pas` 1429). It goes on after the last strike, every four to six frames, until the list of effects of the battle is empty. That list also holds what an earlier event left. A blow with fire, lightning, magic, poison, holy, death or cold damage leaves an effect of 15 to 20 frames, or of 29 to 40 frames when the target resists the second effect. A death under Mind Decay leaves 58 frames. The end of a blow does not wait for them. The spells with the shortest pictures last 7 to 29 frames. In a network game each machine runs the same events in the same order, and the next event starts at another frame on each machine. A machine on which the flames of the last blow still burn draws more numbers during the next spell. From then on the machines throw different dice.

**Port.** The pause is drawn and counted only while a strike is left. Nothing reads it after the last strike. Every number of the generator of the map then depends on the event alone.

Mind Decay sends seven comets, and each comet that finds an enemy strikes it when its path ends. The original draws the length of a path from the global generator, which leftover effects move in each frame. On two machines the comets land in another order, and another unit loses its mind. The port sets the global generator from the seed of the map and the frame of the spell before it lays the path of a comet, and draws the whole path from it. The comets land in the same frames of the spell on each machine.

The survey `BattleRules683Tests.ARangedAttackDrawsTheSameOnEveryMachine` runs each of the 22 ranged abilities and 47 battle spells with a picture against a target in reach, with two more enemies beside it. Each runs alone on four machines: twice alike, once with an effect of 400 frames left over, and once with the global generator changed in each frame. Each also runs after the strike of another unit on ten machines, with pauses from 0 to 100 frames and with a changing global generator. The seed of the map, the damage, the states of the units and the walls are the same on all machines, from six start seeds (the test in the suite keeps two of them). Under emulation, with one start seed, 50 of the 138 rows differ, 46 alone and 4 after the strike. Without the rule for the comets, Mind Decay differs from each of the six start seeds. Recall Spirits and Animate Dead find no dead unit in the survey and draw nothing. Real play shows the same: a Salamander strikes with fire at a unit whose enchanted weapon strikes back, and Entangle follows at once or 100 frames later.

Each draw of a battle that a frame, an effect, a sound or a picture can reach:

| draw | result |
|---|---|
| pause between strikes, `CombatAbilityRangedTokenEvent.Execute` | followed the leftover effects. Fixed |
| free strike on a unit that walks past, `CombatMoveTokenEvent.DefaultMove` | the original passes over a unit that still plays its hit, 3 to 5 frames long. Call Flames ends one or two frames after its hit, so the next unit that walks past the struck one took no free strike when it left at once, and took one when it left later. The port asks for no picture there. Fixed |
| impacts, chain, tremors, cloud, ring and beam strikes of the same event | one draw at a fixed frame of an effect that the event made itself. The same on each machine |
| Self Destruct, Invoke Death, Possess and Wall Crushing | one draw in each event, before its picture. Judged by reading, not part of the survey |
| path lengths of the comets of Mind Decay, which set the order of the strikes | followed the global generator. Fixed |
| path lengths of arrows, stones and drops, which set the frame of an impact | drawn from the global generator. The order of the strikes does not depend on them. The same on each machine of the survey, also when the global generator changes in each frame |
| a blow, a touch, a round attack | one draw per strike, in the order of the strikes. A round attack strikes at fixed frames of its own animation. The same on each machine |
| burning and decay at the start of a turn | drawn inside the end-of-turn event. The same on each machine |
| Sacred Wrath | its picture never ends, in the original neither. The game takes the spell out of its lists (`GameEngine.cs`). Left out |
| sounds and pure pictures | their own generators (sections 10 and 15) |
| the waiting time between two orders of the computer player, `AIExecutor.CaptureTokenCycles` | not in a battle, and it draws nothing |

| layer | handling |
|---|---|
| product tests | `BattleRules683Tests`: `ARangedAttackDrawsTheSameOnEveryMachine`, `AStrikeOrATouchDrawsTheSameOnEveryMachine`, `ASpellDrawsTheSameHoweverSoonItFollowsAStrike` and `AFreeStrikeFallsHoweverSoonTheMoveFollowsAnAttack`, in the port and under emulation |
| oracle, scenarios, frames | emulated |
| persistence | unaffected |

## 231. A web holds the same for both sides (issue 683)

**Original.** A hold counts its turns at the start of the turns of one player, whose number stands in its data. Entangle writes the player of the unit that holds (`AoWAb.PAS`). A web writes nobody, so 0 stays there, the first attacking player. A web of the attacker costs its victim three turns. A web of the defender counts down once before the victim has lost a turn, and costs two.

**Port.** `WebCombatAction` writes the player of the unit that threw the web, as Entangle does. Both webs cost three turns. Three is right by the data: `TotalDuration` is 3, the name of the state shows it as "3/3", and Entangle, the same hold by other means, costs three turns from either side.

Each timed state of a battle and the player it counts by:

| state | counts by | result |
|---|---|---|
| Webbed | nobody, so player 0 | fixed |
| Entangled, by the ability, the spell and the strike | the player who holds | right |
| Turned Undead, by the ability and the spell | the player who turns | right |
| Frozen, Stunned | the player on turn | right. A state from a blow in return, in the turn of the victim, costs the same number of turns by either player |
| Burning | player 0 | the state does nothing between two counts and rolls damage once at each, so it rolls three times by either player |
| Decay | player 0 | has no end, and does its damage once in a round by either player |
| Poisoned, Cursed, Vertigo, Holy Fear, Crusader | days, at the turn of the independent player | one count each day for every unit. Not a matter of the battle. Unchanged |

| layer | handling |
|---|---|
| product tests | `BattleRules683Tests.AWebOfTheDefenderHoldsAsLongAsOneOfTheAttacker` counts the lost turns for a web and for vines, from each side, in the port and under emulation |
| oracle, scenarios, frames | emulated |
| persistence | unaffected. The player of the state was stored before |

## 232. A hold ends though its player has no unit left (issue 683)

**Original.** The end of a turn in a tactical battle passes over each player without a unit (`CombatTE.pas` 178). What counts by the turns of that player stops. A fire that the player lit burns, spreads and goes out at the turns of that player (`CombatFire.pas` 98), so it stays on its hex and does nothing for the rest of the battle. When an ally of that player fights on, a unit that the player entangled, froze, stunned or turned stays held for the rest of the battle. The fast battle gives each player its turn, with or without a unit, and has no such hold.

**Port.** The end of the turn runs the turn of a player that it passes over, for the states of the units and for the fires. The fires burn in the order of their hexes and draw from the generator of the map, inside the event that ends the turn. No player gets a turn from it, and no window of the battle shows it. In the viewer of a logbook each passed turn is one more step, with the sound of a turn and its pause. When the last unit of the battle dies in a passed turn, nobody gets a turn after it. The states of section 231 depend on this rule more than before, because a web of a defender now counts by the defender.

| layer | handling |
|---|---|
| product tests | `BattleRules683Tests.AHoldEndsWhenItsPlayerHasNoUnitLeft` with vines and with a web in the port, and with vines under emulation. `AFireBurnsOnWhenItsPlayerHasNoUnitLeft` compares the fires, the walls and the seed after each turn on four machines, in the port and under emulation. `NobodyGetsATurnWhenTheLastUnitDiesInAPassedTurn` covers the end of the battle |
| oracle, scenarios, frames | emulated |
| persistence | unaffected |

## 233. The will of a possessed body is the will of the spirit inside (issue 683)

**Original.** An Incarnate enters a body and takes it over. When the body dies the spirit is back. Three rules lose a unit there.

1. Charm, Seduce and Dominate refuse a possessed body (`AoWAb.PAS` 5176). Mind Decay takes it (`CombatSpells.pas` 1207). The body dies of the spell, and the spirit appears unhurt on the side of the caster and stays there after the battle.
2. The death of a unit asks its abilities from the last number to the first. Charm has 148 and is asked. Possessed has 107 and puts the spirit in the place of the body. Seduce (29) and Dominate (28) of the body are never asked. A unit that the body took with Charm returns, and one that it took with Seduce or Dominate stays. No unit returns when the spirit leaves the body for another one.
3. The state Charmed, Seduced or Dominated belongs to the form that the spirit leaves. A spirit that is commanded and enters a body is no longer commanded, stays with the side of the commander, and does not return when the commander dies.

**Port.** One rule for each case.

1. Mind Decay refuses a possessed body, because the spell consumes the will of the unit, and a possessed body is "controlled from the inside by a possessing unit".
2. The units that a body took return when the body dies or the spirit leaves it, whichever ability took them, because the commander is then gone, and each other commander frees its units with its death.
3. The command goes with the spirit, into a body and out of a dead one, because "the unit mindlessly obeys the orders of another" speaks of the mind, and the mind is that of the spirit. The spirit returns to its own side when its commander dies, in whichever form it is.

`CombatUnit.DestroyObject` asks only Possessed when a possessed body dies, so no result depends on the numbers of the abilities. A command still ends with the battle, and a unit that is commanded then stays, as before.

| layer | handling |
|---|---|
| product tests | `BattleRules683Tests`: `MindDecayDoesNotTakeAPossessedBody`, `AUnitTakenByAPossessedBodyReturnsWithTheBody` with the three abilities, by death and by leaving, and `ACommandedSpiritReturnsWhenItsCommanderDies` with the three abilities, inside the body and after its death, in the port and under emulation |
| oracle, scenarios, frames | emulated |
| persistence | unaffected |

## 234. A side change behind a city wall after a possession (issue 683)

**Original.** The unit that a spirit enters leaves an entry without a unit in the list of the battle. When a unit changes its side, each entry of the other side values it again. The first of the two questions skips an entry that is destroyed (`Combat.pas` 1408). The second, which only a battle with a wall asks, does not (`Combat.pas` 1450), and fails on the missing unit. Charm, Seduce, Dominate, Mind Decay and the return of a commanded unit then stop halfway. The unit has changed its side, and its commander does not know it, so it never returns.

**Port.** An entry without a unit has the value 0 in both kinds of battle.

| layer | handling |
|---|---|
| product tests | `BattleRules683Tests.ASideChangesBehindAWallAfterAPossession` in the port and under emulation |
| oracle, scenarios, frames | emulated |

## 270. A raised count or flag has a holder (issue 623)

**Original.** A method raises a count that holds events back, does its steps and lowers the count. An exception in a step leaves the count raised for the rest of the game, so the events of that kind never come again. Delphi code has a `try` and `finally` at some of these places and not at others.

**Port.** The method that raises the count gets a `HeldLock`, and a `using` scope gives the count back. The holder gives it back once. When an exception ends the scope and the release fails too, the log takes the second exception and the first one goes on, as in section 166. A release that fails alone leaves as the failure of that step. A scope that opens inside a `catch` block follows the same two rules, because the holder compares the exception at its end with the one at its start. A holder that code disposes by hand inside a `catch` block counts as ended by that exception, so only the log shows a release that fails there. `UpdateBatch` of the engine nodes does the same. A caller that wants the count to stay raised says so with `KeepRaised`, and `Dispose` leaves that count raised. A place with several steps in its teardown runs them all through `TeardownSequence`. A place where a second method lowers the count keeps the two calls, and its teardown runs the lower as a step of its own.

A flag that a method sets and clears, and a value that it takes away and puts back, are in a `finally` block or a holder in the same way. Section 274 lists them.

The analyzer AOW0006 reports a method that raises a count and lowers it outside a `finally` block, a call between the raise and its `try`, and a holder that nothing keeps. A change of the field by hand and the paired method count as one pair. It does not read flags. `analyzers/README.md` lists what it reads as a count and what it does not see.

| layer | handling |
|---|---|
| product tests | `HeldLock623Tests.AHolderGivesItsCountBackOnce`, `AReleaseThatThrowsIsLoggedAndTheFirstErrorLeaves`, `ABatchThatAsksToStayRaisedDoes`, `ABatchGivesItsCountBackOnce` and `AHandDisposeInsideANestedCatchKeepsTheFirstError`, `HeldFlag623Tests.AReleaseThatFailsInsideACatchBlockLeaves` and `AReleaseInsideACatchBlockDoesNotHideTheErrorOfItsScope`, and `HeldCountTests` for the analyzer |
| oracle, scenarios, frames | unaffected. The order of the events of a step that works is the same |
| persistence | unaffected |

## 271. A turn, a day or a start that fails (issue 623)

**Original.** The start of a turn holds back the visibility and the redraw of the map, the end of a turn holds back the changes of the relations, and a new day also holds back the income and the logbook of every player. An exception in a step leaves these counts raised. The map then no longer redraws, the fog stays as it was, and the income and the logbook on the screen stay old until the game ends. A new day of a hot seat game empties the seat first and fills it at its end. A failure in between leaves no seated player, and the end of the turn needs one.

In a simultaneous game without a network the computer players wait until the player closes the first window. The original locks them after it opens the window. A window that ends at once lowers the count before it is raised. That fails the assertion in `Unlock`, and the start of the game stops there.

**Port.** Each of these steps has a holder. A failure gives the counts back and refreshes the map and the relations. The end of a round in a simultaneous game and the effect of a proposal on the races report the relations only after a failure, because a later step reports them otherwise. A new day that fails gives the hot seat back to its player. The flood, the random battle map, a change of the seated player and the visibility walk give their counts back too. The computer players are locked before the first window opens. The lock ends with the window or with its failure, and only once.

| layer | handling |
|---|---|
| product tests | `HeldLock623Tests` makes the turn start, the turn end, the day, the first window, the visibility walk and the flood fail, reads the counts and runs the next one. `HeldFlag623Tests.ADayThatFailsKeepsTheSeatOfAHotSeatGame` and `ARelationStepReportsTheRelationsOnlyWhenItFails` |
| oracle, scenarios, frames | unaffected |
| persistence | unaffected |

## 272. A target choice that fails (issue 623)

**Original.** The choice of a target takes the mouse and locks the keyboard. The end of the choice gives both back and then tells its listeners. An exception at the start leaves the choice half open, and one at the end leaves the keyboard locked, so the keys of the map stay dead.

**Port.** A choice that fails to start ends at once. At the end every step runs: the mouse, the keyboard and the event of the listeners. The first exception goes on. The selection of an army or of a unit in a battle takes the mouse in the same way and follows the same rule.

| layer | handling |
|---|---|
| product tests | `HeldLock623Tests.AChoiceThatFailsToStartGivesTheKeyboardAndTheMouseBack` and `AChoiceThatFailsToEndGivesTheKeyboardBack`, with a key and a second choice after the failure, and `HeldFlag623Tests.ASelectorThatFailsToStartGivesTheMouseBack` |
| oracle, scenarios, frames | unaffected |
| persistence | unaffected |

## 273. A control of a computer player that fails (issue 623)

**Original.** A computer player keeps the control of the group that it moves and the control of the move in a field. The release deactivates the control, disposes it and then clears the field. An exception in between leaves a disposed control in the field, and every later step of that player uses it.

**Port.** The field is clear after a release in every case. A control that fails to start is released at once. The error reaches the log as before, and the next group gets a new control.

| layer | handling |
|---|---|
| product tests | `HeldLock623Tests.AGroupControlThatFailsIsNotKept` and `AMoveControlThatFailsIsNotKept` |
| oracle, scenarios, frames | unaffected |
| persistence | unaffected |

## 274. A field, a flag and a borrowed value after a failure (issue 623)

**Original.** Shadows, unit sprites, pictures of screens and child nodes are disposed first and cleared after that. An exception in the dispose leaves the old object in its field. The end of a map stops at the first exception, so a battle that fails to end leaves the players, the token manager and the songs of the closed map alive.

A terrain change locks its hex with a flag while the sprites change and while the neighbours hear of it. An exception in a sprite leaves the flag set, and that hex never changes its terrain again. Other steps set a flag or replace a value for one call and leave it after an exception too: the crops of a city or a farm, the anarchy and the town quake of a city, a hero that is read from its library or compared with another one, the seed of the rebels, the marks of a path in a battle, the place of an image in its library, the wall state of a unit in a fast battle and the terrain that a question tries out.

**Port.** The field is cleared in every case. `OwningNode.SetChild` puts the new child in its place when the old one fails to leave. The end of a map and of a player runs every step, and the first exception leaves at the end. A terrain change that fails reports its hexes, so the map shows them. The hexes that it did not reach get their old terrain back, and no hex stays locked. The other flags are clear and the other values are back after a failure.

These places keep the original form, because the next use sets the value again or the object ends with the failure: the prefetched token control, the playing state of the song list (the next frame tries the next song), the destroying state of a pack, the seed of a twinkle, the tool tip that draws without its buffer, the cloud that moved this turn (one turn), and the state of the controls that each frame draws.

| layer | handling |
|---|---|
| product tests | `HeldLock623Tests.AMapThatFailsToEndLeavesNoControlBehind`, `AChildThatFailsToLeaveDoesNotKeepItsPlace` and `ATerrainChangeThatFailsReportsItsHexesAndTheNextOneWorks`. `HeldFlag623Tests` makes the terrain change fail at each step, the terrain questions, the crops, the anarchy, the comparison of heroes, the image and the image library. `SelectionNoCurrentUnitTests.CombatPathThatFailsLeavesNoMarkOnTheMap` |
| oracle, scenarios, frames | unaffected |
| persistence | unaffected |

## 275. A sound device that fails to close (issue 623)

**Original.** The sound system and the samples are disposed first and cleared after that. A device that goes away while the player closes it, or changes the sound settings, stays in the field, and each later sound uses the dead device. A sample whose callback fails stays in the list, and every frame calls it again.

**Port.** The field and the list are clear after the release in every case. A system that fails to start is not kept. The next sound settings open a new device.

| layer | handling |
|---|---|
| product tests | `HeldAudio623Tests` makes the start, the end and a sample callback fail and plays the next sound |
| oracle, scenarios, frames | unaffected |
| persistence | unaffected |

## 276. The number of a unit or an enchantment is given once (issue 674)

**Original.** `TUnitControl.GetFreeID` (`Unit.PAS` 39) returns the counter and does not step past it. It steps only while a unit with that id is in the table. When the last numbered unit dies, the next new unit gets the id of the dead one. An event, a group of the computer player or a window that still names the dead unit then names the new one.

The counter of the enchantments of the world (`TGlobalMagicControl`, `Spells.PAS` 2677) starts at 1 in a new control, and a load without a stored counter sets it to 0. 38 stock maps store none. The first enchantment of the world or of a city on such a map gets the id 0. `ValidateEnchantmentID` (`Spells.PAS` 2706) takes 0 for "no id" and numbers that enchantment again at each load.

**Port.** The counter of the units steps past each id that it gives, and past the id of each unit that is registered with one, as a load does. So the id of a dead unit is not given again. A window, a hunting group or a spell that waits for its target holds the unit or the enchantment itself and not the id. So it never takes the new one for the dead one, also when `GateSwitches.EmulateOriginalBugs` gives an id again. A load without a counter of enchantments starts at 1. An own document stores the counters with this meaning (`own-formats.md` 2.2, version 15). An event, a group or an order of an original save can name a dead unit with an id at or above the stored counter. So the load of an original file also steps past the highest id that any member of the file names (`UnitIdVisitor`, issue 711). The members come from the schema, and a test compares the list with it. A document that `aowconv` made from an original save keeps the stored counter of that save, and its load does not look for such an id. An export for the original keeps the numbers, and the original accepts them.

| layer | handling |
|---|---|
| product tests | `IdCounter674Tests` covers a unit that takes the place of a dead one, a stored counter below the id of a loaded unit, and a map without a counter of enchantments, each with the switch on and off. `NamedUnitIdTests` puts the id of a dead unit into each member that holds one, and loads a save with such an id |
| oracle, scenarios, frames | the old rule stays behind `GateSwitches.EmulateOriginalBugs`, so every run against the original keeps its ids |
| persistence | an original without the counter keeps that fact in `$original.$absent`. Its export is unchanged |

## 280. An ability does not return after Reset (issue 465)

**Original.** An owner keeps its abilities as bits with a count. `TAbilityOwner.AssignAb` (`Ability.PAS` 1643) takes the shorter count of its source and clears only the bits below it. `SetAbCount` (1114) shows the old bits of the last byte again when the count grows. In the leader setup (`AoWLeaderSetup.pas` 808 and 837) a player who buys Forestry, presses Reset and buys Mountaineering has Forestry again and pays its points. 14 of the 36 hero records of the game have a pair of abilities that shows this.

**Port.** An owner holds a set of abilities, and Reset replaces it. A bit past the count in a file gives no ability, now or later. There is no emulation, because no recording and no stored file has such a bit: a census of 685,241 stored owners found none.

| layer | handling |
|---|---|
| product tests | `PersistEquivalenceTests.AnAbilityDoesNotReturnAfterReset` buys an ability after a reset, and `ABitPastTheCountIsNotRead` loads a document with such a bit |
| oracle, scenarios, frames | unaffected. No compared run has such a bit |
| persistence | the format is unchanged. A file with such a bit loses it at the next save |

## 281. The stored count of abilities ends at the highest ability (issue 465)

**Original.** The count beside the ability bits never shrinks. `SetAbSet` (`Ability.PAS` 944) raises it to the id and one more, also when it clears a bit, and an ability that leaves does not lower it. A unit that lost its highest ability is saved with a longer list of zero bits, and with a count above 0 when it has no ability at all. `THero.CompatibleHero` (`Hero.PAS` 952) and `TItemControl.RegisterItem` (`Army.PAS` 4786) compare the count too, so a stale count makes two equal heroes or items differ. `TAbilityOwner.ReadWrite` (1762) reads the data of the abilities only when the list of bits is stored.

**Port.** An owner keeps no count. A save in either form has the highest ability and one more, and an owner without abilities stores neither count nor bits. In a file of the original form that the port writes, the property 2 of such an owner is lower, its property 3 is shorter, and the offsets behind them move. The original reads the same abilities from such a file, and it leaves out the data of an owner without abilities. Two heroes or two items that differ only in the count are equal, so a hero of the map that is a copy of the arriving one is recognised and gives up its place. The data of an owner without abilities is read as well, because no count holds the place for it. No stored owner of 685,241 has data and no bit for it. A conversion between the two forms that does not load the game keeps the count of the file (`own-formats.md` 2.3).

A census of 185,092 owners in the original files found 7,494 with a higher count, in 484 files.

| layer | handling |
|---|---|
| product tests | `AbilitySetTests.TheStoredCountEndsAtTheLastAbility`, and in `PersistEquivalenceTests` `AnAbilityListThatIsLongerThanItsAbilitiesIsWrittenExact` and `TheDataOfAnOwnerWithoutAbilitiesComesBack` |
| oracle, scenarios, frames | the comparison of two saves takes the count of each owner on both sides as its bits give it, in the bytes and in the tree. Everything else is compared as before |
| persistence | the converter is unchanged. A file that the game loads and saves loses a higher count |

## 290. A loaded group with the empty mark leaves play (issue 334)

**Original.** A group that loses its last unit gets the mark `Empty` and gives up its first reference. It leaves play when the last work with it ends (`AIGroup.pas` 94 and 321). A save does not store the mark, and a load starts the reference count at 1. The port stores the mark in its own format (section 68). A group that was empty and still held at the save came back with the mark and with a reference that nothing gave up, so it stayed in play for good.

**Port.** A group has no reference count. A loaded group with the mark leaves play when its next `AIGroupHold` ends, as it does without a save in between. A unit that joins the group before that clears the mark, and the group stays.

| layer | handling |
|---|---|
| product tests | `EmptyAIGroupLoadTests.ALoadedGroupWithTheEmptyMarkLeavesWhenItsNextHoldEnds` writes and reads such a group, with and without a new unit |
| oracle, scenarios, frames | unaffected. Under the emulation switch a save omits the mark and a load skips it |
| persistence | unaffected. The stored members stay the same |

## 200. Damaged files get a bounded refusal (issue 671)

**Original.** A stored collection count drives allocation and decoding without a total import budget. A long property table repeats a linear search for earlier ids. A child that starts at the end of its data and an enumeration value outside its declared members read unrelated memory. The original then drops the child, continues, or uses the value that happened to occupy that memory.

**Port.** An original import has one shared budget of 128 MiB of decompressed bytes and 8,000,000 decoded values, including nested campaign maps. It also has 8,000,000 decoded nodes, depth 256, 1,000,000 items per collection, and 16 MiB per string. Bit lists, bit arrays, terrain grids, and all other variable-size collections check their counts before expansion. Fixed-size records and lists keep their declared shapes. The limits follow a census of 556 original files and 412 current own documents. The largest real payload is 14,424,536 bytes, the largest decoded document has 557,661 JSON values, the largest list has 922 items, and the deepest document has 21 levels. No census file has an undeclared enumeration value.

A table with at least 32 entries checks duplicate ids through a hash set. Smaller tables keep the linear scan. The decoded entries and their order do not change. A child that starts at the end of its data gets a corrupt-file refusal in the converter, the original tree reader, and both sides of original comparison. A slot list uses the same threshold for its lookups. The first entry of a duplicate slot still wins, and additions keep their stored order.

A mapped case field checks lowercase hexadecimal text before decoding it. A negative map dimension is refused before grid allocation. Every identity-bearing slot is below the collection limit in both input formats, before an index-keeping game list can grow to that slot. A bit-list count in an own document has the same collection limit as an original image.

Map dimensions are 1 to 255. The container's level count equals its stored levels, every level has the container's width and height, and `HexLevel` equals the level's child index. An own document does not store these repeated values since version 14, so the rule is one for original files (`own-formats.md` 2.3). These checks join the existing document preflight, so a bad map leaves the running game intact. The readers `Byte`, `RawByte`, `SByte`, `RawSByte`, `UInt16`, `Int16`, and `UInt32`, and their list-item counterparts, refuse a value outside their model type with the member, value, and object. `UnsignedByte` preserves every raw byte value. Typed signed-byte ids retain all 256 stored values and their existing id validation. The four ability members widened by the own-format design declare natural-width transfer explicitly. `Int16AsUInt16` keeps its wide resource-index exception. These checks run at load. Save-time refusal stays in the original backend, whose packet callers handle `E_UNREPRESENTABLE`.

An ability data id equals its stored slot. `PlayerIndex`, `RaceIndex`, and combat-party `Position` also equal their slots. The catalog ability and spell lists take their slots from their registered objects, and resource indexes derive from child position, so those lists have no second stored id to compare. A hero inventory has 9 slots, worn items have 6, a player collection has 13 including the independent player, and a race list has 128. An oversized slot refuses the whole file with the member path and slot before child placement and list growth. Image-sequence layers charge the shared value budget once each. A 556-original and 412-owner census found a largest slot of 438, a largest bit list of 32 items, a largest map of 127 by 127, and at most 3 levels. No good file approaches the collection limit or exceeds the original byte range.

An unexpected nonfatal exception during preflight becomes a corrupt-file refusal that names the file. The log retains the original exception and stack. `OutOfMemoryException` stays outside this catch. File reads and engine `CompressStream` inflation stop at the byte limit before further allocation. A refusal leaves the running game and the source file intact.

An original file with an undeclared enumeration value is refused at load with the member and value. This covers direct members, lists, record fields, and image-sequence modes. Own documents retain the numeric representation of an undeclared value, since their validation and use are separate from original import.

| layer | handling |
|---|---|
| product tests | `HostileOriginalTests` generates small hostile images in code, including the three-byte child list, all three missing item checks, aggregate budgets, tables of 1,000, 100,000 and 1,000,000 entries, and enum positions. `SymbolicTests`, `MapShapeTests`, `ListAndSlotTests`, `TreeTests`, and `GameSwitchTests` cover the new document and tree refusals, including slot lists of 1,000, 100,000 and 200,000 entries. `HostilePreflightTests` checks the file diagnostic, the logged original exception, and the out-of-memory exclusion. `StreamReadTests` checks compressed and uncompressed byte limits |
| oracle, scenarios, frames | unaffected. The census found no undeclared enum value, and valid files keep their decoded content |
| persistence | valid original files round-trip as before. Only resource abuse, a child at the end of its data, and undeclared enum values gain a refusal |

## 240. A screen at the end of a game that fails ends as a finished one ends (issue 689)

**Original.** `TPyreScreen.ShowGameOver` (`AOWPyreScrn.pas` 127) sets the overlay to 249 and keeps the log, then loads the pictures and switches the video mode. A failure leaves the overlay up. The map gives the mouse and the keys only to windows at or above that overlay, so nothing takes input. The Continue button of the results screen (`AoWResultsWin.pas` 294) is the place that calls `Handled` and then leaves for the title, the campaign map or the next person. A failure before that click leaves out all of it. A campaign map that fails (`AoWWorldMap.pas`) leaves an empty title window, because the game closed before. `ClearExecuteEventLogBuffer` (`AoWHSMap.PAS` 1917) runs each callback and then deletes the entry. A callback that fails leaves that entry at the head, leaves the later entries, releases no log and stops the end of the turn. A second `ShowGameOver` stores the new log over the old one and does not release the old one. A second `Handled` of one player ends the turn of the person who plays then.

**Port, the chain.** The defeat or victory screen, the results screen and the way out are one chain. A screen of the chain that fails puts back what it changed, and then the whole end that Continue runs is run for it (`ResultsWindow.EndGameOver`): the sounds, `Handled`, the overlay, the callback, the panel, the music, the way out. It runs once. The frame runs it after the map and the windows are done (`PyreScreen.EndFailedScreen`), where a click on Continue runs it too, because the end can close the map and the screen can fail inside a move of that map. The exception of the screen goes on, so the player sees one message. A failure of the end after that message goes to `openaow.log`.

Every step of the end runs, also after a step that failed. `General.ReturnToTitle` is the last way out. It is taken when the campaign map fails, and when the game did not take the fallen player out, because that person would keep the turn for ever. It runs every step too, so a map that fails to close still ends at the title. A switch of the video mode that fails in a game that goes on leaves the map in play.

A second `Handled` of a player does nothing.

| game | what the player sees after a defeat, victory or results screen that fails |
|---|---|
| one person, lost or won | the message, then the title |
| hot seat, another person still plays | the message, then the turn window of the next person |
| hot seat, the last person | the message, then the title |
| campaign mission won | the message, then the campaign map with the mission done, and the next mission starts there |
| campaign mission lost | the message, then the campaign map, and the mission starts again there |
| simultaneous turns, with and without a turn time | the message, then the title. The state of a game that is over with nobody seated lasts for one call, as after Continue, so the turn time finds no game |
| e-mail | the message, then the window that sends the turn to the next person. The last person sees the title |
| network, both kinds of turns | the message, then the title, as after Continue. The port has no code yet that leaves a network session (`MapEvents.TheMapPlayerTerminated`). It shows a message of its own when the player falls, before the first screen and also when no screen fails |

| other way out that fails | what the player sees |
|---|---|
| the campaign map after a mission | the title. The game wrote a won mission to the campaign save `<map>_Won` before the first screen, and a load of that save opens the campaign map with the win. A lost mission starts again from the campaign save that the player has |
| the campaign map at the start of a campaign | the message, then the title |
| the campaign map after a load of a campaign | the message, then the title. The save is unchanged |
| `Handled`, or another step of the end | the title in a game that is over or that did not take the player out. Every other step still runs |
| closing the map on the way to the title (Continue, Exit, Quit) | the message, then the title |
| the window of the leader or the start of the next mission, from the campaign map | the message, then the title |

The scenario setup and the leader window of a single game each take the place of the screen before. When one does not open, the screen before comes back after the message, also with the switch below. The relations window sets its overlay last, so a show that fails closes no other window to the mouse.

The title is the end of the chain. When its own pictures do not load, the game has no screen left to show.

**Port, what a failed show puts back.** The show of a defeat puts back the overlay, the panels, the song, the fire sample, the directory and the video scene. It also puts back what lies outside those values:

- The music fades in to the volume of the slider again. The show had faded it to 0.
- The screen returns to the size it had. A mode that was already applied is applied again with the old values (`VideoDialog.RestoreScene`).
- The event queue puts both overlay values back to the pair from before the log (`MapEvents.TheMapExecuteEventLog`), after it hides windows that opened during the log. When the show closed a window that was open before (section 168), the overlay goes to 0, as after any close of that window.

A fast battle that fails before its window opens ends its viewer and puts the overlay back to the value after the close of an earlier fast battle. The viewer drops the open mark when that open did not finish, so the next battle does not end an open that has no logbook.

**Port, the event queue.** `ClearExecuteEventLogBuffer` deletes the entry first and then runs the callback. This order also holds without a failure. Each failure goes to `openaow.log` and none leaves, so End Turn ends the turn at the first press.

A second `ShowGameOver` of a different log replaces the first one and does not call its callback. Section 168 still leaves the pyre out of the close-first rule.

The other shows of the queue set the overlay and then show the window, or set the overlay last, after the window is visible. Hiding that window clears the overlay. The queue restore covers a throw before the window counts as visible.

With `GateSwitches.EmulateOriginalBugs` each of these paths stays as the original left it. The original can reach the picture load, the video mode, the unguarded clear, a results screen that fails, a campaign map that fails, a fast battle that fails, an overlay a log leaves up, a second `Handled` and a title that stops at its first step that fails. No path in this section stays fixed while the switch is on.

| place | left after a throw | fixed or safe | why |
|---|---|---|---|
| `PyreScreen.ShowGameOver`, victory and defeat | overlay 249, fire, song, music volume 0, panels, video scene, screen size | fixed | the show puts them back, the end of Continue runs, and the exception goes on |
| `PyreScreen.FinishScreen` and the results | overlay 249, the title window without a panel, `Handled` not called | fixed | the end of Continue runs, way out included, and the exception goes on |
| `ResultsWindow.ContinueBtnClick` | the steps behind the one that failed | fixed | every step runs, and the title is the last way out |
| `WorldMap.ShowCampaignMap`, after a mission, at the start and after a load | overlay 249, the world panel or an empty title window, the game closed | fixed | the title opens. Each caller has left its own screen by then |
| `General.ReturnToTitle` | the steps behind the one that failed, the title hidden | fixed | every step runs |
| `FastBattleWindow.ShowCombatEvent` | overlay 49, the viewer marked open | fixed | the viewer ends and the overlay returns |
| `MapEvents.TheMapExecuteEventLog` | the overlay of the failed show | fixed | both overlay values return to the pair from before the log, or to 0 when the show closed a window that was open |
| `ClearExecuteEventLogBuffer` | the failing entry stays, later entries stay, the turn does not end | fixed | every callback runs, and each failure goes to the log file |
| `ArenaDialog.ShowArena` | the overlay, then the window is visible | safe | hide runs `ClearEvent`, which sets the overlay to 0. The queue restore covers a throw before the window is visible |
| `PopupWindows.ShowInformationBook` | the overlay is the last statement, after the book is visible | safe | closing the book sets the overlay to 0 |
| `CityScreen.ShowCity`, `ProductionScreen.ShowPlace` | the overlay is the statement before the window. Work that throws is earlier | safe | hide clears the overlay |
| `NewTurnDialog.ShowNewTurn` | no overlay in the show | safe | there is no input lock. Hide runs `FinishDialog` |
| `SpellBook.ShowResearchEvent`, `ShowResearchedEvent` | the work, then `ShowBook` sets the overlay and shows the book | safe | a throw before the book leaves the overlay down, also when the show closed the book of an earlier log |
| `CombatChoice.ShowCombatType` | overlay 49, then the work, then the window | safe | hide and the queue restore clear the overlay |
| `RelationWindow.ShowRelations`, `ShowDiplomaticEvent` | overlay 49, then the work, then the window | safe | the queue restore covers a throw before the window |
| message, joins, wizard tower, items, password, mail, tutorial, help, army and hero info, magic | the overlay is set in the show or in the book, and hide clears it | safe | the same hide and the queue restore |
| target selection, load progress, combat map events, disjunction | outside this item | safe | these are not a queue show at the end of a game, and the battle-end files stay as they are |

| layer | handling |
|---|---|
| product tests | `EventWindowGameOverFlow689Tests` and `EventWindowGameOverQueue689Tests`: `AFailingScreenLeavesAsTheContinueButtonDoes` runs each kind of game of the first table with a first screen and with a results screen that fails, `AFailingScreenOfACampaignKeepsTheCampaignAndItsWins` the campaign, its start and its load, `AnEndThatFailsReturnsToTheTitle`, `ASecondReportOfTheDefeatDoesNothing`, `ATurnEndsWhenAWaitingCallbackFails`, `AFailingShowDropsTheOverlayOfTheWindowThatItClosed`, `AFailingDefeatScreenGivesTheScreenSizeBack`, and the clear, a second show and a fast battle. The defeat and the clear run with the switch on too. The network rows run without a second machine |
| oracle, scenarios, frames | emulated. A compared run has no failing picture load and no callback that fails during a clear |
| persistence | unaffected |

## 300. A load keeps the file it prepared (issue 715)

**Original.** `OpenSelectedGame` (`AoWFileDialog.pas` 324) loads `FLastFileName`. The save click writes the name it just saved into that field (402) before the exit callback sets `DelayedEvent` to 2. The next frame then opens the file that was just saved.

**Port.** The request to load is one value: the full path, the kind, the time stamp and the prepared object. `OpenSelectedGame` uses that path. Install, cancel and a close each use the request up once. `LastFileName` stays the name the player edited last. With no prepared request, `OpenSelectedGame` loads `LastFileName`, as a command-line open does. A direct save that never opens the window leaves `LastFileName` on the chosen load, and that load opens. There is no emulation branch. A compared run does not save through this window and then load.

| layer | handling |
|---|---|
| product tests | `Issue715LoadAfterSaveTests` reads a scenario loaded after a scenario save, a campaign loaded after a scenario save, a scenario loaded after a campaign save, a direct save that never opens the window, and a deferred open with no prepared request |
| oracle, scenarios, frames | unaffected. A compared run does not save through this window and then load |
| persistence | unaffected. The prepared request is not a stored field. The file that opens is the one the player chose |

## 301. A failed victory save still shows the results (issue 716)

**Original.** `FinishScenario` (`Diplomacy.pas` 2415) writes the campaign save as its last step and has no handler. A failed write leaves the victory status set and never builds the results event or ends the other players. A later report of the same status does nothing. `RestartScenario` (2431) writes no file.

**Port.** Only the victory write is caught. The catch writes a host log line with the exception before the warning. The other warnings that use this text do the same. The warning is the turn autosave text "Could not save %s" with the short name `GetAutoSaveFileName` returns. For a world-map campaign of faction 0 that name is the map name, an underscore, the translated Won and the campaign-save extension the host writes. A world-map campaign of any other faction uses a hyphen in that place. The short name is Valley-Won plus the extension when the map is Valley. The results event and the loss of each other playing player still run. `RestartScenario` still writes nothing. Section 240 still covers a results screen that fails after this write. There is no emulation branch. A failed disk is outside compared runs, and a successful write is unchanged.

| layer | handling |
|---|---|
| product tests | `Issue716VictorySaveTests.AFailedVictorySaveStillShowsTheResults` refuses the write for turn play and for simultaneous play. It reads the warning "Could not save Valley_Won.oacg", one results event for the winner, and the other player's loss |
| oracle, scenarios, frames | unaffected. A compared run writes the victory save |
| persistence | unaffected. A successful victory save is the same file. A failed write leaves the previous campaign file in place |

## 320. The resting army keeps the hex (issue 688)

**Original.** A save stores `amMoving` on the army that is in a move. The load clears that flag (`Army.PAS` 1915) and then shows one army on the hex. The sprite of the army that was moving was put back on top of the hex, so that army keeps the hex and the other one is the one that steps aside. A garrison that was standing in its town leaves the town empty.

**Port.** The load still clears `Moving` after it has been read, and it remembers the bit on that army (`Army._wasMovingWhenStored`) until the map separates the hex. The mark is a private field of the army. It is set in `PersistFields` on a load, read by `SeparateArmies`, and cleared after that pass. It is not stored. When a loaded hex holds more than one army and the army the hex shows was moving, an army that was not moving keeps the hex and every other army steps aside. When two of three armies were moving and one rested, that resting army keeps the hex. The count of moving armies is not part of the choice. The army that keeps the hex is the first occupant that was not moving. When the army the hex shows was not moving, it keeps the hex. When every army on the hex was moving, or none was, the army the hex shows stays and the others step aside, which is the rule in section 220. A hex with one army is left as it is. Each crowded hex is separated once, so the order of the walk does not leave an extra army on it. A garrison therefore stays in its town. The bits are forgotten after every hex has been separated, so the next save does not store a move that the load already finished. Under `GateSwitches.EmulateOriginalBugs` the separation does not run, and the shown army keeps the hex as before.

The bit is the stored signal. `InitializeMove` sets `Moving` for the whole move and `FinishMove` clears it, so an exit during a move has the bit and a finished army does not. The save writes `Mode` before the load clears the bit, so the file still contains it. A path is stored on the move event without the step index, and a unit sprite stores its facing without the step, so those do not say which army was moving. Two armies that share a hex for another reason in section 220, a quick battle or a Town Gate, do not have the bit, and the shown army stays.

| layer | handling |
|---|---|
| product tests | `StormMoveSave676Tests.ALoadedMoveLeavesTheRestingArmyOnTheHex` walks an army onto a town that already holds that player's garrison, saves at the exit and loads. The garrison unit stays on the town and the walker stands one hex away. `ALoadedHexWithTwoMovingArmiesKeepsTheOneThatRested` puts a second moving army on that hex before the save. The army that was not moving stays, and both movers stand off it. `TheSaveOfTheExitKeepsAnArmyOnTheHexOfAnotherOne` still keeps every unit and leaves no hex with two armies |
| oracle, scenarios, frames | emulated. A compared run keeps the shown army |
| persistence | the format is unchanged. The load reads the existing `Mode` bit and does not store a new field |

## 321. A computer player's turn start continues after a failed step (issue 693)

**Original.** `TTurnPlayerControl.NewTurn` (`PlayerC.PAS` 589) activates the token control, shows the turn notice, runs the inherited start, and then activates a computer player. `TPlayerControl.NewTurn` (`PlayerC.PAS` 177) credits gold and morale, counts the day, walks the turn start and raises the turn-started event as one sequence. An exception in any of these steps leaves the procedure. The computer player is not activated and does not move that turn. Issue 623 gives the map and visibility counts back and still lets the exception leave.

**Port.** For a player who is not human, each step is separate. A step that fails is logged with its name and is not run again. The later steps run, and the computer player is activated, so that player takes the turn and the game goes on. The steps are the token control, the turn notice, crop income, gold and morale, the day, the turn-start walk, the selected army, the turn-started event, the completed turn start and the mana victory. Crop income and the mana victory already stay out under the emulation switch. The debug save keeps the catch it had. A human player's start still stops at the failure. `GateSwitches.EmulateOriginalBugs` keeps that stop for a computer player too. `OutOfMemoryException` and `AccessViolationException` still leave. The turn-start walk is one step. A node inside it is not given another catch. Section 261 still gives an army its lock back. A simultaneous turn calls the same inherited start and then activates the player, so a failure in that start still reaches the activation. An independent player is not human and follows the same rule.

| layer | handling |
|---|---|
| product tests | `ComputerTurnStart693Tests` makes the turn-started step throw for a computer player. The log names `turn started`, the completed turn start still runs, the map shows that the player is moving, the executor drives the player and the turn passes to the next player. The same failure in a simultaneous game still drives the player and the executor runs a cycle. With the switch on, the exception leaves and the player is not driven. `HeldLock623Tests.ATurnStartThatFailsKeepsTheMapAndTheVisibilityAlive` still expects a human turn start to throw |
| oracle, scenarios, frames | emulated. A compared run that throws during a computer turn start still stops there |
| persistence | unaffected |

## 322. Reply is hidden when the sender has left (issue 700)

**Original.** Reply builds a message back to the sender (`AoWRelations.pas` 901, `Player.PAS` 1185). `CreateDiplomaticAction` returns no action once that player is not playing. The window still opens the compose panel. Cancel then uses the missing action.

**Port.** When the action's source is not playing, Reply is hidden. The window hides a control that does not apply. It does not disable one. The button is set when the message is shown and on each glow tick while the message panel is open, so a sender who falls during a simultaneous game loses Reply and the window stays open. Cancel then hides the window, and that hide finishes the dialog. Reply does not open the compose panel when the sender is out or when the new action is missing. An impersonated message shows the other player's name and still replies to the source, so Reply follows the source. The seated player who is not playing already ends this show. Under `GateSwitches.EmulateOriginalBugs` Reply stays visible, the compose panel still opens with no action, and Cancel keeps the old path.

| layer | handling |
|---|---|
| product tests | `DiplomacySender700Tests` shows a message from a player who has already left, hides Reply and closes the window with Cancel. It leaves the sender while the window is open in a simultaneous game and does the same. With the switch on, Reply stays and Cancel leaves the window open |
| oracle, scenarios, frames | emulated. The diplomacy window is reachable in play, so a compared run keeps the original click |
| persistence | unaffected |

## 323. Windows that name a player when that player has left (issue 700)

The search is for a step in a window that needs a living player and fails when the player has left. The only window that builds a new diplomatic action is `RelationWindow.ReplyButtonClick`, and section 322 covers it. The other places below were read and left as they are.

| place | result |
|---|---|
| `RelationWindow.FillPlayers` | already hides a player who is not playing |
| `RelationWindow.ShowDiplomaticEvent` | already ends the show when the seated player is not playing |
| Accept, reject and send on `RelationWindow` | use the action the window already holds. They do not build a new one. Send uses the seated player's token |
| Leader pictures on the relation window, the new-turn dialog, the pyre, the results, the magic window, the spell book, the unit window, setup events and the world map | draw the leader the player still has. They do not ask whether the player is playing |
| `MessageReceiveDialog` | shows a defeated player's shield. Close hides the window |
| `ChatWindow` | colors a listed player. It builds no action. Send is not implemented |
| `TaskBar` and `SetupEvents` | already limit the list to a playing or terminated player |
| `MapEvents.RefreshRelations` | calls `ShowPlayerActions` and `ShowPlayerInformation`, which do not require a playing player |
| `DiplomaticActionEventLog.IsDueAfterBattle` | already skips an unanswered offer whose source has left. A message is still shown |
| `CityScreen.SelectAction` | city actions. The issue records that case as settled, and this item does not change it |
| `DiplomacyAIPlayerAction` and the proposal executors | not windows. `CreateDiplomaticAction` returns null and the caller already handles that |

| layer | handling |
|---|---|
| product tests | the reply cases are in section 322. This section records the search and changes no other window |

## 310. The phone asks once which start to run (issue 722)

**Original.** The original has no importer. The files sit beside the program under the names the installer wrote.

**Port.** `GameDataImporter.Next` is the one decision. It returns `Play`, `Import`, `ImportAfterDamage`, `ImportIncomplete` or `ImportDamaged`. A failure that is not game data returns `Play` and writes no mark. A failure of the game data writes the mark and returns `ImportDamaged`. With no failure, a mark returns `ImportAfterDamage` and the mark is deleted. A folder the start accepts returns `Play`. A folder that exists and already has a refusal returns `ImportIncomplete`. Anything else returns `Import`. Android creates the player folder and opens its log before `ReadyToPlay`, and it creates the game folder only after that check passes. `GameStart` does not call `Next`, so the import screen is the call that consumes the mark. A recreated import screen reads the stored mode and does not ask again. iOS already has its log before the gate. `Import`, `ImportAfterDamage` and `ImportIncomplete` show the import screen and continue to the host only after it returns. `ImportDamaged` shows one message and stops. `Play` after a caught failure shows the plain stop.

| layer | handling |
|---|---|
| product tests | `MobileImportTests.ThePhoneAsksOnceAndASecondStartPlays`, `APlayerFileStopsAndAGameFileAsksAgain` and `AnEmptyFolderAsksAndAPartialCopySaysIncomplete` |
| oracle, scenarios, frames | unaffected |
| persistence | unaffected |

## 311. A start that fails on the game data offers the import again (issue 722)

**Original.** The original has no second import. A broken install stays beside the program.

**Port.** On Android and on iOS, `IsGameDataFailure` walks the exception and its inner exceptions. `OutOfMemoryException`, or a file of the player, returns false and writes no mark. Every other failure writes `<folder>.reimport`. A mark that cannot be written is logged and the offer still stands. A file of the player has layer `user`, or a path segment `Save`, `EmailIn`, `EmailOut` or `User`, or it lies under the host player folder. A failure that names no file is game data. An install name that differs only by letter case is game data. The player sees the fixed message and the log keeps the name. The e-mail index stays a player file. One try covers its checksum and its read. A mismatch or a file that does not open logs one warning that names `egames.pfs` and leaves the list unloaded. The next start that sees the mark opens the import screen and deletes the mark. A player who leaves without a file gets the normal start the next time. A completed import deletes the mark too. The desktop start does not use this offer. Only a failure before the first frame is a failed start. An error in the frame loop keeps the stop from before this offer and writes no mark. When the start recorded a game file, the fixed message stays and the offer is written. When the recorder is empty, the player sees that the game did not start. A game file error gives the player sentence and the bare file name. Any other error gives its message. On a phone that sentence says that the game files can be added again at the next start if they are the cause. The desktop does not add that sentence. When the only recorded files are in the player folder, the player sees that sentence and no offer is written. The host creates the shared list when it starts, before any other flow, so a forked flow writes into the same list. Game files that fail after the host has asked wait until the next frame, and the game goes on. The files that wait in that frame share one message. One file keeps the sentence that names it. An image library says its pictures are missing. A dictionary says its texts are missing. Several picture files list each name and say that their pictures are missing. Several dictionaries say that their texts are missing. A mixture, and any other group, says only that the files are damaged. On a phone the reimport mark is written once for that message, and the message adds that the next start offers to add the game files again. A path under Save, EmailIn, EmailOut or User writes no mark and shows no message. A file of layer user is named as a file in the player folder and writes no mark. The outer catch of each host reads the recorder before it writes its text. When the start recorded a game file, the player gets that damaged-files text. When the recorder is empty and the run is playing, the same catch says that the game did not start. A missing ResStr.mld is named, because the game cannot show its texts without it. On the desktop that text is a message box with no window, because the host is already gone. The playing flag is set before the window is created and cleared after the ask has shown its message. An error after that ask does not show the start message again. A tool run returns before the flag is set and stays silent. `IsPlayerFile` reads only the part of the path below the startup directory. A folder named User or Save above the game is not a player file.

| layer | handling |
|---|---|
| product tests | `MobileImportTests.AFailedStartOffersImportAgainAndAGoodCopyReplacesOnlyTheGame`, `ACancelledSecondImportLeavesTheSavesAndTheOffer`, `TheImportOfferIsOneStart`, `APlayerFileIsNotAFailureOfTheGameData`, `AFailureWithNoFileAsksForTheGameAgain`, `ANamedGameFileAndARecordedFileBlameTheGameFiles`, `TheHostListIsSharedWithAForkedFlow`, `AGameFileAndAnAmbiguousInstallAreFailuresOfTheGameData`, `ASilentToolAndAPlayingStartAreTheOuterChoice`, `AGameFolderWithUserAndSaveInItsPathStillRecordsItsFiles`, `FilesWaitingInOneFrameShareOneMessage`, `AChecksumNamesTheFileAndAnyOtherErrorGivesItsMessage`, `AMissingResStrIsNamedAndAnotherDictionaryIsNot` and `AFileInThePlayerFolderIsNamedAndWritesNoMark`. `EmailTurnFolderTests.ARefusedEmailIndexLeavesTheStartWithTheFileInTheLog`, `AChecksumMismatchNamesTheEmailIndexAndLeavesItUnloaded` and `AnEmailIndexThatDoesNotOpenLeavesTheStartWithTheFileInTheLog`. `GameContentStartTests.ACutTargetLibraryIsNamedOnceAndALaterLoadKeepsItsOwnReason` |
| oracle, scenarios, frames | unaffected |
| persistence | unaffected. Saves stay in the player folder |

## 312. The start and the import require the files the game opens (issue 722)

**Original.** The game reads `Release.hss` as a scenario set when it starts, and it opens the set files, the image libraries and the dictionaries beside it.

**Port.** `GameContent.Required` names the files under `Release`, `Images`, `Int`, `Dict` and `Scenario` that the engine opens at creation and at the start of a game. Music, films and sound are not in the list. Only names that every version of the game has are in it. The import checks the list before it replaces the present copy, and a missing name leaves that copy in place. `CanStart` checks the same names by existence and logs each missing one. A folder that does not exist logs one information line, `No game files yet`, and lists no names. A folder that exists and lacks a required file still logs those names. The screen says the copy is not complete. `GameContent.CampaignMaps` names the scenario maps stored by `Keepers.CAM` and `Storm.CAM`. The import checks that list before the swap, with the same words as any other missing file, and a missing map leaves the present copy in place. `CanStart` does not refuse a copy that lacks one of those maps. It writes the missing names to the log, and the player plays everything else. `Release.hss` is refused when the reader reports it truncated, with a bad checksum, corrupt, badly compressed or badly laid out, or when the read ends early. `E_TYPE` and any other error of the program are logged and the copy is accepted. A reader that has not used a game type loads `Aow.Game` and runs its module initializer, which registers the enum and record catalogs. `Assembly.Load` returns before that initializer, so the reader runs it itself. `HoldsGame` stays the short check that a restore uses. The desktop check `ConfiguredPaths.MissingShippedContent` stays an exact spelling. On Windows a case-sensitive directory still hides a mixed-case copy from `FindGame`, and the same copy is found on Linux and on macOS.

| layer | handling |
|---|---|
| product tests | `GameContentStartTests.TheStartListCoversWhatTheTitleOpens`, `AMissingFileOfEachClassRefusesTheStartAndNamesItself`, `ACutFileKeepsTheStartExceptForRelease`, `APartialZipLeavesThePresentCopy`, `AZipWithACutReleaseLeavesThePresentCopy`, `AFreshProcessReadsTheRealReleaseFile`, `TheCampaignMapListMatchesTheTwoCampaigns` and `AMissingCampaignMapIsLoggedAndAZipWithoutItLeavesTheCopy`. `MobileImportTests.AnUnreadableReleaseFileIsRefused`, `AStartRefusesAReleaseFileTheReaderCannotRead`, `AHandBuiltReleaseFileReads`, `AMixedCaseGameIsPresentForTheStart` and `AMissingFolderLogsThatThereAreNoGameFilesYet` |
| oracle, scenarios, frames | unaffected |
| persistence | unaffected |

## 313. Save, EmailIn and EmailOut exist on first use (issue 723)

**Original.** The save and e-mail dialogs change to `Save`, `EmailIn` and `EmailOut` and ignore a failed directory change. A missing folder then offers a name in the previous directory, and a sent turn takes the own extension.

**Port.** `PlayerFolders` creates the three folders on the first start on iOS and on Android, and the folder `Text` for the languages of section 364. The file dialog reads `Save`, `EmailIn` and `EmailOut` with `DelphiPaths.ExtractFileName`, creates a missing one of those three, and offers a name only after the directory has opened. A folder that does not open shows an empty list and an empty path, in the save event, in the dialog show and in the e-mail load. It also clears the save name and the file name. Opening that empty name does not load a file and leaves the directory and the list unchanged. The campaign folder that does not open shows the message that the folder did not open. The sound search clears its song list and returns when `Songs` does not open. A restore of a directory the process had already opened stays a restore.

| layer | handling |
|---|---|
| product tests | `PlayerFoldersTests.TheFirstUseMakesTheFoldersOfSavesEmailAndLanguages`, `EmailTurnFolderTests.ATurnGoesToEmailOutAndTheReceiverFindsIt`, `ASaveOffersNoNameWhenTheFolderDoesNotOpen`, `AClosedFolderShowsNoListAndNoPath`, `AClosedCustomFolderShowsNoListAndNoPath` and `AClosedEmailInShowsNoListAndNoPath`. `WorldMapLoadFailureTests.AClosedCampaignFolderShowsItsMessage` |
| oracle, scenarios, frames | unaffected |
| persistence | unaffected. The turn file keeps the `.asg` name |

## 314. Conceal Area particles use the hex center at every detail (issue 719)

**Original.** `TConcealAreaHS.Show` (`GlobalSpells.pas` 259 to 294) assigns `Xhp` and `Yhp` only inside the `AnimationDetail = 2` branch. The particle loop always runs and reads those locals. The source marks them uninitialized outside high detail.

**Port.** The center is computed before that branch, so both positions of the view move the particles at every detail. The hex images stay inside the high-detail branch. The draws of `PresentationRandom` stay in the same order. With `GateSwitches.EmulateOriginalBugs` the center stays inside the high-detail branch, and the other details draw from the corner, which is the port's stand-in for the uninitialized locals.

| layer | handling |
|---|---|
| product tests | `ConcealAreaDetailTests.ParticlesFollowBothViewsAtEveryDetail` and `EmulatedParticlesStayAtTheCornerBelowHighDetail` |
| oracle, scenarios, frames | emulated. A compared run keeps the original placement |
| persistence | unaffected. The draw has no stored state |

## 315. A load does not call a good save corrupt when the game files failed (issue 722)

**Original.** A save the game cannot read is reported as damaged. The original does not continue after a missing set file and then blame the save.

**Port.** A set file that does not read is recorded once, with its name, on the load that is in progress. A later load that ends in an error of the program uses `E_TYPE`. The errors are `NullReferenceException`, `InvalidOperationException`, `InvalidCastException`, `IndexOutOfRangeException`, `NotSupportedException`, `ArgumentException` and a conversion whose code is `E_TYPE`, including when one of those is an inner exception. When a set file was recorded, the message names those files and says the save was not read. It does not say the save is corrupt. The same words are used on the desktop. Damage of the file being read, and a missing key in that file, stay `E_CORRUPT`. The same recorder holds an image library or a dictionary that did not read. `LoadHss` drops the set files of the previous set, and the set that loads next records its own. Entries recorded before the host asks stay on the start message. A later load names an entry only when it was recorded since that load began, or it is a set file of the set loaded now. A file already recorded takes the generation of the present load. It is not logged again and it is not queued again. `BeginLoad` is one counter at the head of `Load`, `Open` and `LoadOrRaise`. Each call starts a new load. The note stores that same counter. `FailedStartMessage`, `DesktopDamagedFiles` and `DamagedStart` use the entries recorded before the host took over. `DamagedFiles` uses the names of those entries. `ProgramReadFailure` uses the load text. `VerifyUnits` uses the set-file flag and shows no box. `Any` and `Text` list every entry still held, and the tests use them. While a set file is recorded, `VerifyUnits` writes the missing unit back to the default and shows no box. A game image library shows no box of its own. A library under `User` keeps its box. A version 4 image library whose header length is past the end of the file is damaged. The check reads the length the header stores, and it does not apply to an earlier version. Heroes and items are written without a checksum. The reader records them when the read throws. `TitleScr.ILB` is required by existence and the start does not open it. The title scene uses `TitleM.ILB`. After the engine is created the host asks the recorder once. On a phone the start stops and the next start offers the import. On the desktop one message names the files and the title still appears. The recorder lives in namespace `Aow.Rtl.Host`. Game files that fail after that ask share one message after the frame, and the game goes on. That message comes before a draw-fault text that is still waiting. A missing picture of a library that failed to read is written to the log and queues no draw message. A null library is that same miss, so a missing file's later draw queues no second message, and a null library from another cause has only its log entry. The key of that miss carries a mark, so a miss at the same place whose library did read still reaches the player. A round attack stops counting at picture 0 and the missing picture is reported. A name the resources ask for that is not on disk is logged as a missing library and noted. The link returns null.

| layer | handling |
|---|---|
| product tests | `GameContentStartTests.AGoodSaveWithAMissingHeroSetIsNotCalledCorrupt`, `AHalfSetAndHalfLibrariesAreRecordedWithoutAUnitBox`, `AHalfImageLibraryIsRecordedAndAPlayerLibraryKeepsItsMessage`, `AHalfDictionaryIsRecordedAndAPlayerDictionaryIsNot`, `TheStartDoesNotOpenTitleScr`, `AHalfTitleScreenStillFailsTheLengthCheck`, `AVersion3LibraryIgnoresAStaleLength` and `ACutTargetLibraryIsNamedOnceAndALaterLoadKeepsItsOwnReason`. `ControlStyleConstructionTests.ADamagedFlagLibraryIsStillTheLibraryOfTheFlags` and `APlayerLibraryLinkThrowsAndIsNotRecorded`. `MobileImportTests.AKnownFileTakesTheGenerationOfThePresentLoad`, `ALaterAimOfADamagedTargetLibraryQueuesNoDrawMessage`, `ADamagedCombatLibraryLogsTheMissAndQueuesNoDrawMessage`, `ANotedMissAndAPlainMissOfOneKindStayApart` and `AMissingLibraryDrawQueuesNoSecondMessage`. `BattleAIOverflowShapeTests.ARoundAttackOnAnEmptyLibraryStops` |
| oracle, scenarios, frames | unaffected |
| persistence | a good save is left as it is. The message names the game file that did not read |

## 317. The import screen says what is wrong and shows its whole text (issue 722)

**Original.** The original has no import screen.

**Port.** After damage the title is "Add the game files again" and the first line is "The game files on this device are damaged or incomplete. Your saved games are kept." The message at a failed start ends with "Open OpenAoW again to add the game files again. Your saved games are kept." A picked copy whose `Release.hss` the reader calls damaged says "This copy of the game is damaged. Download or copy it again." An install name that differs only by letter case is written to the log and is not shown. The iOS import screen puts the labels in a scroll view. After layout each label takes the screen width, up to 560 points, so the last paragraph gets a height and the player can scroll to it. The Android screen already scrolls. While a message shows, the last paragraph of the explanation is left out on both phones, from `ExplanationFor`. That paragraph says the file is unpacked into the game's own storage and can be deleted afterwards. A plain import keeps it.

| layer | handling |
|---|---|
| product tests | `GameContentStartTests.APartialZipLeavesThePresentCopy`, `AZipWithACutReleaseLeavesThePresentCopy`, `AMissingFileOfEachClassRefusesTheStartAndNamesItself`, `MobileImportTests.AnUnreadableReleaseFileIsRefused` and `AMessageLeavesOutTheUnpackParagraph`. The iOS project is not in the solution, so the scroll is not in this run |
| oracle, scenarios, frames | unaffected |
| persistence | unaffected |

## 318. A failed load tells the player the sentence and the save name (issue 722)

**Original.** A damaged save is reported with the words the original used for that failure. The original has no format code and no stored path in that message.

**Port.** A message that comes from a format diagnostic leads with the sentence, then the name of the file that diagnostic stores, without its folder. The file path is left out where the text is made, in the five places that build a read, write or decode message, through one helper. The helper drops a quoted path. When that pattern does not match, it still drops the file name it was given, in either slash form, and the match does not depend on the language of the system. An empty result of the helper says the file is not there. `PlayerSentence` does not clean. It keeps the member path and the refused value. An empty message says the file was not read. The file path and the code go to the log only. The same split is used on the desktop. The file dialog, a refused scenario set, and a hero or item list that did not load follow this wording. A dictionary that fails during a campaign load names that dictionary. A dropped object keeps the class and the object path. A conversion uses the sentence there, and that line leaves the member path out because the line already names it. The log keeps the file path and the code.

| layer | handling |
|---|---|
| product tests | `FileDialogPreviewErrorTests.ARefusedPreviewLogsThePathAndTheCode`, `AnEmptySentenceSaysTheFileWasNotRead`, `APathThatIsTheWholeMessageSaysTheFileIsNotThere`, `AQuotedPathWithAnApostropheLeavesTheReason`, `AMissingFileADeniedFileAndAFullDiskLoseThePath`, `ASentenceKeepsTheMemberPathAndTheValue` and the other preview and open assertions in that class. `DroppedObjectReportTests.AConversionDropShowsTheSentenceAndLogsTheCode` |
| oracle, scenarios, frames | unaffected |
| persistence | unaffected. The save is left as it is |

## 324. The way to the background saves the settings, and the layout is right during a battle (issue 756)

**Original.** `FormDestroy` saves the layout of the windows and the sound settings. A process that ends without it loses them. `TGeneral.SaveLayout` (`AoWWinMan.pas` 464) reads the place of the map window from the window, and a battle moves that window to its battle place. The original asks the player to leave the battle before it exits, so it does not save during a battle.

**Port.** A phone ends an application in the background without `FormDestroy`. `MainForm.SaveSettings` writes these settings at the exit, when the application goes to the background and when the system ends it. A failure goes to the log and shows no message. An event from a thread other than the window thread saves nothing and leaves a warning in the log. The player can leave the application during a battle, so `SaveLayout` then writes the place that the map window returns to as the place of the world map, and the present place as the battle place. The height of the chat window is the one before the battle. The same holds on a desktop when an error ends the game during a battle.

| layer | handling |
|---|---|
| product tests | `SuspendSettingsTests.TheWayToTheBackgroundWritesWhatDisposeWrites` reads the file after the event and again after `Dispose`, and the bytes are equal. `AnExceptionOnTheWayToTheBackgroundGoesToTheLog` and `OnlyTheBackgroundAndTheEndOnTheWindowThreadSave` check the watch. `EventWindowLayout756Tests.TheLayoutSavedDuringABattleKeepsThePlaceOfTheWorldMap`, `AMapWindowThatFillsItsSpaceIsSavedAsNoPlace`, `ABattlePlaceDoesNotBecomeThePlaceOfAWorldMapThatFillsItsSpace` and `TheLayoutSavedDuringABattleWithoutSoundsKeepsTheHeightOfTheChatWindow` save before, during and after a battle |
| oracle, scenarios, frames | unaffected. No compared run goes to the background |
| persistence | saves are unaffected. `settings.json` keeps its form |

## 330. Concealed units keep their identity while an army changes (issue 748)

**Original.** `TArmy.FConcealedUnits` is a byte whose bit i names the unit at slot i. `TArmy.Update` sorts the units and then fills the byte again. A removal or a new order inside `BeginUpdate` leaves the old byte in place until the update. A read in that window names the unit that moved into the slot. With concealed A and visible B, bit 0 selects A. Removing A makes it select B.

**Port.** `Army.ConcealedUnits` holds the concealed troops themselves. A read against the current army drops a troop that left, so the example has no concealed current unit. `ConcealedUnitsCount`, crown display and player visibility no longer retarget the old slot. The full update rebuilds the list in army order as before. No compared recording reaches the stale window, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `TroopSelectionTests.ConcealedSelectionKeepsIdentityWhenAnEarlierUnitLeaves` removes the first unit under `BeginUpdate` and finds no concealed current unit |
| oracle, scenarios, frames | unaffected. The stale window is outside the compared runs |
| persistence | unaffected. Concealment is not stored on an army |

## 331. A selected army keeps the chosen units after a removal or a new order (issue 748)

**Original.** `TSelectedArmy.FSelectedUnits` is a byte whose bit i names the unit at slot i. A removal or a new order of the army leaves that byte in place. The next update and the next order read the units at the old slots. With A, B and C in an army and bit 1 set, removing A changes the choice from B to C.

**Port.** `SelectedArmy.SelectedUnits` holds the chosen troops themselves. `Update` drops a troop that left and keeps the identity of every troop that remains, independent of its slot. A new order carries the same references. No compared recording reaches the stale choice, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `TroopSelectionTests.SelectedArmyKeepsTheChosenUnitAfterAnEarlierOneLeaves` chooses the second of three units, removes the first under `BeginUpdate`, and finds the same unit id in the choice |
| oracle, scenarios, frames | unaffected. The stale choice is outside the compared runs |
| persistence | unaffected. The selected army is runtime state |

## 332. A second unit-selector setup drops the first accepted choice (issue 748)

**Original.** `TUnitSelector.Setup` fills the selectable-unit mask but leaves the selected-unit mask from the previous setup. When the second list has fewer slots or different units, the old bits select no unit or another unit. `THealingUnitSelector.Setup` inherits this behavior.

**Port.** `UnitSelector.Setup` replaces both `SelectableUnits` and `SelectedUnits` for the new unit list. A second setup starts with an empty accepted choice. No compared recording opens one selector for two lists, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `UnitSelectorTests.ASecondSetupDropsTheUnitsAcceptedByTheFirst` accepts a wounded hero, sets up the selector with a healthy hero, and finds both selections empty |
| oracle, scenarios, frames | unaffected. A compared run does not reuse one selector for two lists |
| persistence | unaffected. Selector choices are runtime state |

## 335. Trampled crops of a farm lower the relation (issue 762)

**Original.** An army that ends its turn on the crops of an enemy destroys them. `TCity.CropTrampled` adds -5 to the relation of the race with the player of the army. `TPlayerCropStructure.CropTrampled` (`Crops.pas` 294), which a farm uses, subtracts -5, so the relation rises by 5.

**Port.** The relation falls by 5 for a farm too. With `EmulateOriginalBugs` it rises, because a compared run can read the relation.

| layer | handling |
|---|---|
| product tests | `OriginalBugs515Tests.TrampledCropsLowerTheRelation` ends the turn of an army on the crops of a farm and of a city, in both modes |
| oracle, scenarios, frames | unaffected. They run with `EmulateOriginalBugs` |
| persistence | unaffected. The relation keeps its form |

## 336. Wall Crushing strikes the wall under a unit (issue 515)

**Original.** The start step of `TCombatAbilityTouchMoveTE` stores the unit on the target hex. It then takes the wall as the target when the ability is Wall Crushing, but the strike looks at the stored unit first. The wall takes no damage, the unit takes no damage and can strike back, and the move points of the attacker are gone. `TWallCrushing.CanTouch` refuses a unit as its target, so the unit is never what the ability means. The move onto a hex with a unit is impassable for this ability, and a click on an enemy there does nothing, so neither a player nor the battle AI starts the event there.

**Port.** The event stores no unit for Wall Crushing. The wall takes the damage of an empty wall hex. The unit on it keeps its hit points, does not strike back, and stands in the rubble when the wall falls, as after other damage to its wall.

The owner of the project decided on 2026-12-31 that a unit with Wall Crushing can choose a wall that an enemy stands on. This is a rule of the port. With the ability selected, a standing wall or gate with an enemy on it is an empty wall hex for the pointer, the path, the cost, the click and the search of the battle AI (`TacticalBattleUnitHexSprite.CanCrushWallUnder`). Only the target of the path is allowed, and no path leads through a held hex. Everything else is as in the original. Without the ability a click there is an attack on the unit. A unit of the own side or of an ally on the wall keeps the wall from being chosen. Rubble under an enemy cannot be chosen. Self Destruct strikes the unit on the wall. The battle AI has no new plan. It planned Wall Crushing on held walls before, and the search for the way then failed. With `EmulateOriginalBugs` the event and the choice are the ones of the original.

| layer | handling |
|---|---|
| product tests | `OriginalBugs515Tests.WallCrushingStrikesTheWallUnderAUnit` runs the event twenty times against an empty and a held wall hex in both modes. `HeldWall515Tests` clicks twice on a wall and on a gate, empty and held, and compares the pointer, the path, the cost and the damage. It searches the way to a wall that is empty, under an enemy, under a friend and rubble, with Wall Crushing, with Self Destruct and without an ability. It runs turns of the battle AI at an empty and a held wall. All of it in both modes |
| oracle, scenarios, frames | unaffected. They run with `EmulateOriginalBugs` |
| persistence | unaffected |

## 337. The auto combat box works for every player of a battle (issue 515)

**Original.** `TTCPlayer.SetAuto` starts the plan of the battle AI again when the seated player has the turn and its place equals `FIndex`. Nothing writes `FIndex`, so it is 0. The first player of the battle gets a new plan, and for the others the plan of an earlier use goes on.

**Port.** The place of the player in the list of the battle is compared. With `EmulateOriginalBugs` it is place 0.

| layer | handling |
|---|---|
| product tests | `OriginalBugs515Tests.AutoCombatStartsThePlanAgain` seats the first and the second player in both modes |
| oracle, scenarios, frames | unaffected. They run with `EmulateOriginalBugs` |
| persistence | unaffected. The field was not stored |

## 338. A unit that flees a tactical battle keeps its other states (issue 515)

**Original.** `TCombatMoveTE` (`CombatTE.pas` 319) sets the status of a unit that flees to `[csFled]`. The fast battle adds the flag to the status. The lost flags are the damaged mark, the end of the turn and `csActivated`. The end of the battle does not read them, so the unit goes home with its experience and its hit points. A change of its side reads `csActivated`. When a dominated unit flees and its commander then dies, the unit gets its own player back and stays in the list of the other side.

**Port.** The flag is added, as in the fast battle. The unit joins the list of its own side again. The old form runs with `EmulateOriginalBugs`.

| layer | handling |
|---|---|
| product tests | `OriginalBugs515Tests.AUnitThatFledFollowsAChangeOfItsSide` lets a dominated unit flee and kills its commander, in both modes |
| oracle, scenarios, frames | unaffected. They run with `EmulateOriginalBugs` |
| persistence | unaffected. The status keeps its form |

## 339. The heroes of a library have different library ids (issue 515)

**Original.** `THeroLibrary.AddChild` looks for the library id of a new hero among the unit ids of the library. Two heroes can share a library id, and a hero whose id matches a unit id gets another one. After `$0FFFFFFF` the counters of the hero and the item library start again at 0, and 0 means no id. The counters of the items (`TItemControl`, `Army.PAS` 4761) and of the structures (`TStructureControl`, `Structur.PAS` 3252) of a map do the same.

**Port.** The library id is looked for among the library ids, as in section 3 for items. A hero without a library id gets one. All four counters start again at 1, as the ones of the units, the events and the AI groups do. No compared run comes near the end of a counter or adds a second hero with the same id, and the 50 heroes of the shipped library have different ids, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `OriginalBugs515Tests.AHeroLibraryNumbersALaterHeroWithTheSameLibraryId`, `AHeroLibraryKeepsALibraryIdThatOnlyMatchesAUnitId`, `TheIdsOfALibraryStartAgainAtOne`, `TheIdsOfItemsAndStructuresOfAMapStartAgainAtOne`, and `ALibraryFileWithTwoEqualIdsLoadsWithDifferentOnes`, which writes and loads a file of each kind |
| oracle, scenarios, frames | unaffected |
| persistence | the form is unaffected. A library file with two equal ids gives the second hero or item a new id at the load |

## 340. A new library is written where the game reads it (issue 515)

**Original.** `CreateLibrary` of the hero and of the item libraries writes the new file to `Release`. `ReadUserLibraries` reads `User`, so the library is gone at the next start. A name with an extension keeps its period, and `Mine.ahl` becomes the library `Mine.`.

**Port.** Both methods write to `User`, and the name ends before the period. Only the editor of the original calls them, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `OriginalBugs515Tests.ANewLibraryIsReadAtTheNextStart` creates both libraries and reads them with new managers |
| oracle, scenarios, frames | unaffected |
| persistence | unaffected |

## 342. A refusal without a text opens no window, and the refusals a player can learn from have a text (issue 733)

**Original.** A refusal of an order carries a text or none. Where it carries none, the window calls `ShowWarning` or `ShowMessage` with an empty string. That plays no sound and clears the line of the task bar, so an earlier message vanishes and the click looks dead. The census of the item counts 23 places where a player reaches this: 20 empty lines and 3 empty labels under a waiting order. Examples are Select in the arena window with a unit that left the game, Buy at a tower that holds no spell, Disband of a transporter that carries units, Accept of an offer that has its answer, Produce Merchandise at a shipyard, Warp Party where no hex takes the party, a prepared Concealment in the spell book of a battle, and an order while the player is busy.

**Port.** A refusal without a text is silent: `GameMap.ShowRefusalWarning` and `ShowRefusalMessage` show nothing for it and leave the line as it is. `WarnUnlessAllowed` and the ten other places that showed `Text ?? ""` use them. A label under a queue order still shows an empty text, because an empty label is no window. Eleven refusals that a player can reach and learn from have a text, through `AbilityRules.TranslatePortText` and `TranslateAddedRefusal`. The first shows a text of the port in the language of the game (section 361), the second translates a text of the original with the installed dictionaries, and both give no text while the original is emulated:

| window | text |
|---|---|
| arena, Select, a checked unit left the game or reached the highest rank | A selected unit can no longer be trained. |
| wizard's tower, Buy, no spell | This tower has no spell for sale. |
| unit window, Disband of a transporter with units | Unload the transporter first. |
| relation window, a notice chosen again | This message has been sent already. |
| relation window, Accept, Reject or Send of an offer that has its answer or ran out | This offer is no longer open. |
| city queue, a Migrate order to the race of the city | The city has this race already. |
| city queue, a Migrate order to a race that no own or allied city has | No own or allied city has this race. |
| spell book of a battle, a global spell or a unit spell of the map only (Concealment, Cosmagic Surgery) prepared before the battle | Cannot cast spell in combat |
| city queue, Fortify of a finished wall | Max. fortify level reached. |
| production screen, Produce Merchandise at a shipyard, and at a production place that is razed or in construction | This place produces no merchandise. |
| spell book, Cast of a prepared Warp Party where no hex takes the party | There is no place to warp the party to. |

The two texts of the game (`Cannot cast spell in combat` and `Max. fortify level reached.`) are texts that a neighbor already used. Warp Party answers through its own verdict (`Spell.ActivateWithVerdict`). Its refusal changes nothing: no mana is taken, no order goes out, and the army stays selected. The mode that reproduces the original unselects the army, as the original does before it finds that no hex takes the party. The answer of every verdict stays as it was. Only `IsAllowed` decides, and a computer player and the rules never read a text. The refusals that stay silent are the order of a busy player (an order runs, it is not the turn, the game is over, the turn timer ran out) and the guards that no click reaches. `RefusalRegister733Tests` lists each of them with its reason, fails when a new refusal without a text is not on the list, fails when a window reads the text of a verdict in a place that is not on its list of readers, and fails when a new member hands on the answer of a silent member. The text of issue 666 for a Disjunction that lost its enchantment is translated in the same way.

Each text fits the line that shows it. `RefusalTextWidth733Tests` loads the task bar with the real fonts, sets the screen to 640 and to 734 pixels and eight playing players, which leave 259 and 353 pixels of the line after the insets of the edit, and measures every text of the item in the font of the control. The widest text is 234 pixels. The three labels under a waiting order in the city screen and the production screen have room for every text. The two labels of the info window sit in a panel of 114 pixels at the left of a window of 200 pixels. Its centred text runs over the left edge of the window by 16 pixels for the city that has the race already, by 29 pixels for the missing race and by 6 pixels for the finished wall, which is the original text. The layout stays as it is, and the test names these three overflows.

With `GateSwitches.EmulateOriginalBugs` the eleven texts are null and a silent refusal shows the empty line of the original, so that a compared run reads what the original gives.

| layer | handling |
|---|---|
| product tests | `RefusalText733Tests` clicks the window or reads the label for each text and reads the line of the task bar, with and without the switch. It checks that a busy order opens no window, that a Warp Party without a hex takes no mana and sends no order, and that the spell book of a battle shows the text for both kinds of prepared spell. `RefusalTextWidth733Tests` measures the widths. `ADisbandOfATransporterWithUnitsOnBoardTellsThePlayerWhy` in `FiveSiteTroopDisposalTests` clicks the unit window. `Issue666WindowTests` reads the text of the disjunction. `RefusalRegister733Tests` reads the sources for every refusal without a text, for every read of a verdict text and for every member that hands on a silent answer |
| oracle, scenarios, frames | emulated. The texts are null and the empty line stays. No compared run clicks a refused order that has no text |
| persistence | unaffected. A verdict is not stored |

## 343. A missing typographic glyph draws its plain form (issue 773)

**Original.** `TImageLibraryFont` measures and draws the glyph of `Cp1252.Byte` of each character. A character with no image is a gap of 5 pixels, and the font warns once. A space stays quiet. The shipped fonts have no glyph for byte 146, so the curly apostrophe in the map name Oracle's Eye draws that gap and warns. They also have no glyph for byte 0. The title stores zeros in the published-by line, the North America line and the Europe line, and those zeros draw the gap and warn.

**Port.** With `GateSwitches.EmulateOriginalBugs` off, a missing byte 145 or 146 draws and measures the apostrophe, 147 or 148 the straight quote, 150 or 151 the hyphen, and 133 three periods, when the font holds that plain glyph. Measure and draw use one lookup. The stored text stays as it is. A font that holds the byte uses its own glyph. Every other missing character keeps the 5 pixel gap and the warning. With the switch on, a missing glyph has no plain form, so it keeps the 5 pixel gap and the warning. The three title lines are empty strings, so they draw nothing and raise no warning. An empty text stays empty with a dictionary and without one. A player sees the German title Speichern unter with its three dots, and the story of Oracle's Eye.

| layer | handling |
|---|---|
| product tests | `ContentMissTests` builds its own fonts. With the switch off, the width and the pixels of Oracle's Eye with byte 146 equal the straight apostrophe, and the same holds for bytes 145, 147, 148, 150, 151 and 133, including the German save title. With the switch on, those bytes keep the gap and one warning. A font that holds 146 uses that glyph. A character with no plain form keeps the gap and one warning. The title sequence runs its three pages with no glyph warning. `GlyphIndexTests` checks the same rule on every installed font |
| oracle, scenarios, frames | emulated. The comparisons with the original run with the switch on and are equal |
| persistence | unaffected. The text in the map and the dictionary stays byte for byte |

## 345. The windows beside the side panels keep the minimum width of the panels free (issue 776)

**Original.** `TGeneral.ResetLayout` (`AoWWinMan.pas` 231) computes the width of the side panels from the height of the image, 200 by 216 for the world map and 150 by 170 for a battle. The map, the realm, the magic and the chat window keep that width free. The panels have the minimum widths 200 and 150, and they enforce them later, when they take their size. The two widths agree from 480 rows on, and the original has no lower image. The port has (issue 663), and there the map ran under the panels: 50 columns at 734 by 372, and 38 columns in a battle.

**Port.** `General.SidePanelWidth` takes the larger one of the computed width and the minimum widths of the panels, once for the world map and once for the battle. The panels and every window beside them use that value. From 480 rows on nothing changes, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `SidePanelWidth776Tests` checks each column and the rectangles at eight image sizes, and a click on the last column of the map |
| oracle, scenarios, frames | unaffected. Their images have 480 rows or more |
| persistence | unaffected |

## 346. The Help menu opens the page of the project (issue 777)

**Original.** The third item of the Help menu, on the world map and in a battle, reads "www.ageofwonders.com" and opens `http://www.ageofwonders.com` (`AoWPWindows.pas` 115). That address leads to the page of a newer game now.

**Port.** The item reads "Website" and opens `https://github.com/int19h/open-aow`. The address is `PopupWindows.ProjectWebsiteUrl`. Both menus use the translation of the port (section 361). No rule of the game reads the item, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `HelpMenuWebsite777Tests` reads the item of both menus in English and in the four other languages and clicks it. `OfflineStubTests.HelpMenuShowsTheTwoHelpTopics` covers the handler |
| forms | the original form keeps its text. The changed item is a row of the generator's list of changed texts, and the generator puts it into the layout |
| oracle, scenarios, frames | unaffected. No compared frame shows a Help menu |
| persistence | unaffected |

## 347. Windows have a second layout on an image lower than 480 rows (issue 778)

**Original.** The lowest image has 480 rows. Most windows (`UseManagerBorders`) keep the 48 rows of the bottom bar free (`TAOWWindow.SetSize`, `TGeneral.Manager.BorderBottom`), and a window that is too high loses rows for good.

**Port.** `WindowManager.IsSmallImage` tells whether the image is lower than 480 rows. On such an image a modal window covers the bottom bar (`WindowManager.BottomBorderOf`), because it is above the bar and takes every press. The other windows keep the 48 rows free. A window or a panel can have a `SmallLayout`, which moves, shortens or hides its controls. The window makes these changes when the image becomes small and takes them back when it does not stay small, also while it is open. A window or a panel that a small image moves or shortens gets its place and its height back too. `General.IsTouch` tells whether the presses come from a finger. A page of the title window takes the height of the image in place of its 480 rows with `BaseWindow.TakeImageHeight`. A modal window with rows at its lower edge that show nothing (`Window.EmptyBottomRows`) keeps its height and hangs those rows off the image. A drop-down list opens above its field when it does not fit below and there is more room above. From 480 rows on nothing changes, so there is no emulation switch.

| window | on an image lower than 480 rows |
|---|---|
| Game type (`MultiWindow`) | the page has the height of the image, and the pane with "Back to Title" lies directly below the upper pane. On an image lower than 340 rows it lies over the free rows of that pane, so the button stays on the image (issue 788) |
| Hero info, a hero joins | the window keeps its 376 rows, and its 34 empty rows hang off the image. An image lower than 342 rows shortens it |
| Open file, turn start, combat selection | the window covers the bottom bar, so it keeps its height. On an image that is lower than the window, the list of files gives the missing rows of Open file, so the field with the name of the file stays whole (issue 791), and the map gives the ones of the combat selection. The turn start hangs its 34 empty rows off such an image (issue 788) |
| E-mail settings of a game | the window covers the bottom bar, so it keeps its height. On an image that is lower than the window, the name of the game goes up by half of the missing rows, and the heading of the addresses stays clear of it (issue 791) |

| layer | handling |
|---|---|
| product tests | `SmallLayoutTests` checks the rules with real windows at five sizes. Four of them are small, and 640 by 320 is the lowest image of the Android host. `WindowLayoutCheck` checks a window at one size: each control is inside the image and gets its own press. It also compares the controls before and after a small image: place, size, alignment, limits, text, pictures and whether they take a press. `SmallImageStateTests` opens the relations, the battle, the unit window, a city, event texts and the results with the longest names of the loaded data, with English and with German texts. `SmallWindowTests` checks the windows of the table and the lists. `SmallWindowSurveyTests` lays out every window and keeps the list of the controls that a small image still cuts off or covers. It also puts a text with the highest and the lowest letters into every input field and every combo box, at 640 by 480 too, and no neighbor covers a row of it |
| oracle, scenarios, frames | unaffected. Their images have 480 rows or more |
| persistence | unaffected |

## 348. The books fit on an image lower than 480 rows (issue 778)

**Original.** The book of `TAoWBookWindow` is 599 columns wide and 465 rows high: 400 rows for the book and 65 rows for the bookmarks that hang down from it. A spell page shows four spells (`TSpellBook.UpdateSpellPages`), and the book remembers the page of each player (`FPlayerPages`). The gold and the mana slider of the transfer screen have 9 rows, and the arrows beside its slots have 13 columns.

**Port.** On a small image (section 347) the window keeps the 400 rows of the book, or as many as the image has. It takes the first 11 rows from the top, where the pages do not start yet, and the rest from the lower edge. The page corners stay on the image. The bookmarks are at the sides, attached to the pages: `BookmarkPictures` turns the pictures of the game by a quarter. The check mark and the man stay upright on the turned ribbon. The bookmarks of the pages are on the left, the red X and the blue check mark on the right. The casting points move with the bookmark of the title page. A page of the spell book and of the research book shows three spells. They stand closer together on an image lower than 330 rows (issue 788). The book remembers the first spell of the page and not its number, so the same spell is on the open page at every size. Nothing of this is in a save. A page turn copies 368 rows of the page without a color key. The squeezed book of a small image was shorter than that, so the turn put the mask color and remains of the old page on the image below the book, and they stayed there. Now the page ends above the lower edge of the book. An image of 360 rows moves the text of a campaign page up by 12 rows, so its 16 lines stay. An image of 320 rows has room for 13 of them, and the scroll bar shows the others. The transfer screen leaves out the line below the title there, and everything above its buttons moves closer together (issue 788).

For a finger, on an image of any size, the two sliders and the arrows of the transfer screen have a larger area (`TouchAreas`, 24 pixels on each side). The nearest control gets the press, and a control under the finger keeps its own. The look does not change, and the mouse has no such area. From 480 rows on nothing else changes, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `BookSmallLayoutTests` opens the four books at five sizes and at 640 by 350: the places, the bookmarks, the remembered page, the page turn in both directions and with a change of the size, the image after a turn against the same page opened directly, the way back to the full layout, and the areas for a finger. `BookPageTurnTests` turns the pages at the size of each device |
| oracle, scenarios, frames | unaffected. Their images have 480 rows or more, and they have no finger |
| persistence | unaffected |

## 349. The automatic battle and the relations fit an image lower than 480 rows (issue 778)

**Original.** The window of the automatic battle and of a battle replay has 460 rows (`TFastCombatWindow`), the window of the relations has 432 (`TRelWindow`). Both need an image of 480 rows.

**Port.** On an image lower than 480 rows (section 347) both windows have a second layout.

- The battle has 372 rows, or the height of a lower image. It leaves out the dragons with the circle at the top, which repeats the two units that fight. The curls around the two shields stay. The parties, the walls, the texts and the buttons move up as one block. On an image lower than 355 rows the shields, and then the middle party at the top, stay at the upper edge and do not go above it. The text with the round and the result has no row above that party on an image lower than 345 rows, so the window draws it over the upper rows of the party (issue 788).
- The relations have 370 rows. The row of icons between the leaders and the races goes away. The same icon is a small badge on the portrait of each leader, and its text is the second line of the tool tip of the portrait. A gold frame marks the selected leader, which stays in its row. A selected race moves up by 10 rows as before. On an image lower than 370 rows the row of icons above the races gives the missing rows. On one lower than 358 rows that row goes away too. Its icons are badges in the corner of the portraits of the races, and a gold frame marks a selected race, which then stays in its row (issue 788).

From 480 rows on nothing changes, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `SmallBattleWindowTests` watches battles of two, five and seven parties, with and without walls. `SmallRelationWindowTests` opens the relations of two, seven and twelve leaders and goes through an offer. Both press the buttons at five sizes and compare the full layout before and after |
| oracle, scenarios, frames | unaffected. Their images have 480 rows or more |
| persistence | unaffected |

## 350. The title, the player setup, the leader setup and the level-up window fit a small image, and a finger selects a value (issue 778)

**Original.** The title scene (`TTitleScene.DrawScene`), the player setup and the leader setup have 480 rows, and the level-up window has 432. The values of a leader and of a hero change with arrows of a few pixels (`AttUpClick`, `AttDnClick`). In step 3 of the leader setup the six spheres stand in one ring, and a leader never has picks in two opposing spheres (`TLeader.CanAddSphere`).

**Port.** These changes apply on an image lower than 480 rows (section 347):

- Title: the scene still stands in the middle of the image. The spheres go up until their names are on the image, and a press there counts where they stand. On a narrow image the last name stands above the version and not beside it (issue 788). The title starts at row 2. The intro stands between the title and the spheres.
- Player setup: the page has the height of the image. The pane with the network players and the chat is hidden. The options end above the three buttons. The options that only a network game has (tactical combat, its "always view" and the preferred side) stand in one row below the sides, with white labels. A player who is not the host sees the first two in grey and cannot change them. On an image lower than 358 rows the sides and the options stand closer together, so that row stays on the image (issue 788).
- Leader setup: the page has the height of the image. The race of a campaign leader stands beside the name. Step 2 has three columns: the values, the abilities of the leader and the available abilities. It takes the room of the pane with the portrait. Step 3 has the spheres in two rows, with each opposing pair one above the other. The pairs come from `MagicSphere.Opposite`, which `Leader.CanAddSphere` uses too. On an image lower than 358 rows the names of the spheres stand beside them, and everything in the steps 1 and 3 and in the pane with the portrait stands closer together (issue 788).
- Level-up: the window covers the bottom bar, and its two lists are shorter. On an image lower than 358 rows the lists keep two entries, and the portrait ends higher (issue 788).

On an image of any size a finger works in another way than a mouse in step 2 of the leader setup and in the level-up window (`General.IsTouch`, `PointSelection`). The arrows are gone. A completed tap on a value selects it with the colors of a list. A hold or the start of a drag leaves the value selection alone. The two buttons below the lists then say "Decrease" and "Increase" and press the arrows, so the rules for the points and the limits are the same. One thing is selected at a time over the values and both lists. A button is grey when it changes nothing. With a mouse nothing changes, also when the finger and the mouse change places in the open window. The two buttons use the translations of the port (section 361).

For values and lists, as elsewhere, two nearby taps within 500 ms form a pair. The second tap goes to the first tap's place. A third tap starts a new pair at its own place. A hold, a drag or a contact cancelled by the system ends the wait for a second tap.

| layer | handling |
|---|---|
| product tests | `SmallSetupWindowTests` checks the places at five sizes, the return to the full layout, the presses, and each value from its lowest to its highest number with a finger. `SmallImageStateTests` opens the player setup of a network game as host and as guest and of an e-mail game, and the level-up window for a hero with no ability and with every ability |
| oracle, scenarios, frames | unaffected. Their images have 480 rows or more and their presses come from a mouse |
| persistence | unaffected |

## 351. The windows of the places and of a unit on an image lower than 480 rows (issue 778)

**Original.** The screens of a city and of the other production places have 432 rows, and the unit window has 417. The unit window has the tabs Abilities, Info and Items. Info shows the type, the alignment and the race relation above the description of a unit or the spheres of a hero. Items shows the body between two columns of the backpack above one row of five items on the ground.

**Port.** The windows use the small layout of section 347. From 480 rows on nothing changes, so there is no emulation switch.

| window | on an image lower than 480 rows |
|---|---|
| City (`CityScreen`), shipyard, builders guild and node (`ProductionScreen`) | the picture of the place loses the rows that the image does not have, and the panels below it move up. The two pillars are hidden. The picture of a city shows a part 66 rows lower than its new middle, so the town and its wall stay in it. Only the drawing adds these rows, and it leaves the scroll position alone. A picture that the player scrolls to its upper or lower edge is at that edge on an image of any size. The other places have no such rows |
| Unit (`UnitWindow`) | the window is 680 columns wide, or as wide as the image, and as high as the image. The player cannot drag it |
| Unit, tabs | a fourth tab before Items shows the description of a unit ("Description") or the spheres of a hero ("Spheres"). Info keeps the three facts side by side. The open tab stays open when the unit or the image changes. A tab that the new case does not have gives way to Info (the fourth tab) or to Abilities (Items) |
| Unit, items | the backpack is a block of three columns at the left of the body, and the ground a block of nine slots at the right. The items on the ground fill the columns from top to bottom. One press of an arrow moves the block by one column of three items, and the last page keeps a free slot. An image lower than 342 rows has no room for three rows of slots. The backpack has two rows of four there, the ground shows six items in two rows, and an arrow moves it by two items. The body and its picture stand higher, with the rings closer to the torso (issue 788). The slots 6 to 9 (`Gnd6` to `Gnd9`) and the page of the fourth tab exist only in the port. The window gets them on the first small image, so the loaded window equals the original form |

The places and the unit window keep this layout down to 320 rows, the lowest image of the Android host. The picture of a place gives these rows too. The ornament in front of the picture of a city ends behind the panel then.

The two new tabs use the translations of the port (section 361). A new size of the image leaves the unit window open with its tab (section 380). The end of a target selection opens it again without `ShowUnit`, and an item in the hand of the player is still there then.

| layer | handling |
|---|---|
| product tests | `SmallPlaceScreenTests` checks every page of a city and of each kind of place at five sizes, the scroll position, and both edges of the picture from a small image to a full one and back. `SmallUnitWindowTests` checks every tab for a unit, a hero and a leader at five sizes, the open tab, the moves of an item between body, backpack and ground, and an item in the hand while the image changes |
| oracle, scenarios, frames | unaffected. Their images have 480 rows or more |
| persistence | unaffected |

## 352. The pages of a campaign and the end of a game on a low image, and the campaign map for a finger (issue 778)

**Original.** The pages have 480 rows. On the campaign map (`AoWWorldMap.pas`) the description of a destination shows while the pointer is on the marker, and one click goes there.

**Port.** On an image lower than 480 rows (section 347) each page has the height of the image.

| page | on an image lower than 480 rows |
|---|---|
| Choice of the faction | the name, the text and the buttons move up. The two halves go up to 36 columns to the outside, as far as the image has room beside the picture. When the name has no room between the frame in the picture and the text, the picture goes up with the name, but its two spheres stay on the image. That is 32 rows on an image of 320 (issue 788) |
| Campaign intro | the picture stays bound to the lower edge, so the text scrolls over the same part of it |
| Campaign map | the upper rows of the map are above the image, 56 at most. The map, the places and the pawns follow one number (`WorldMap.ImageCut`). The buttons stand in one row, the portraits are smaller, and the description takes the place of "Select a Destination". The portraits of Show Info have at least 30 rows. On a very low image they stand higher on the map for that, and the three lowest names of places move up until they end above the buttons (issue 788) |
| Defeat, victory | the picture goes up together with the text. The victory goes up only as far as its text needs, so that the portrait stays above the rider. On an image lower than 360 rows the text comes first, and the portrait covers a part of the rider (issue 788) |
| Results | the portraits and the button stay at the lower edge |

When the presses come from a finger (`General.IsTouch`), the campaign map works in two steps on an image of any size. A tap counts when the finger lifts (section 362). A hold or a drag on a place, either pawn or the background leaves the choice and the description alone. The first tap on a place shows its description and puts a red ring on it, and the second tap goes there. A tap on another place marks that one, and a tap beside the places removes the mark. A tap on the pawn of the other faction shows its description where no place lies under it. A place that lies partly under that pawn gets the tap. A place that lies partly under the pawn of the player gets the tap. The description stands at the top, where the hand does not cover it. The mouse works as in the original on every image. Nothing else changes from 480 rows on, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `SmallCampaignPagesTests` checks each page at four low sizes and at 640 by 480, a tap on all 84 places of both campaigns, the names of Show Info against the buttons and the portraits in five languages, a place under the pawn of the other faction, and the two steps of a finger at five sizes |
| oracle, scenarios, frames | unaffected. Their images have 480 rows or more, and their presses come from a mouse |
| persistence | unaffected |

## 353. The side panels are a stack of title bars on an image lower than 480 rows (issue 778)

**Original.** World Map, Party or Structure, and Events are floating panels at the right of the map, and Battle Map and Unit are the ones of a battle. Each has at least 216 rows on the map, and 170 and 262 in a battle. The player moves them, changes their size, minimizes them and closes them. Buttons in the bottom bar bring them back. Two panels need 432 rows, so on a lower image they cover each other.

**Port.** On a small image (section 347) the panels are a `SidePanelStack`. Their title bars are always visible at the right edge, 17 rows each. One panel is open at its place in the stack and fills the height that is left. A press on a title bar opens its panel. A panel without content has no title bar. The Target Selector takes the place of Party or Structure while the player aims. The column keeps the width of section 345, so the map ends where the stack starts and centers beside it.

| event | open panel |
|---|---|
| a new game, a loaded one or a new battle | Party, Structure or Unit when something is selected already. Otherwise the first panel from the top that the player did not close on a full image, and the first one when all are closed |
| the image becomes small | the first of these that has content: Target Selector while the player aims, then Party, Structure or Unit, then the first panel from the top that is visible on the full image |
| a selection on the map | Party or Structure |
| a selection in a battle | Unit |
| the player starts to aim | Target Selector |
| the aiming ends | the panel that was open when it started. When the image became small during the aiming, the one that opens without it |
| the selection ends while its panel is open | the panel that was open before it. When the image became small during the selection, the one that opens without it |
| the selected party, structure or unit changes, or a new day starts | no change |
| the map comes back after a battle or a story | no change. The start of a battle ends the selection |

The buttons to minimize and close a panel are gone, and the help and center buttons stay. The buttons of the bottom bar that only show and hide a panel are gone too, and the others move together. A closed panel is a window with `Window.CutRows`: only its title bar is there, and its controls keep the places of the open panel. A window that lost rows in this way is as high as the one that cut them wants, so its smallest height (`MinHeight`) counts only for a whole window. An open panel has no smallest height in the stack either, because the stack shares out the rows of the image (issue 788). The two small maps keep the proportions that they have on an image of 480 rows (`ScannerField`). They are in the middle of their panel, and paper fills the rows above and below. The list of events shows its newest entry whatever height the panel gets, and a list that the player scrolled back keeps its place (`ListBox.KeepsEnd`, issue 784). A place, a size and a minimized or closed state from a full image comes back with the next full image, in the same run or after a restart (section 365). One change of the display resets the layout more than once before the next frame. Each of these resets ends with the places of the player, so the way to full screen, the video dialog and a larger window keep them (issue 786). A reset that the player asks for forgets them. While the image is small the registry keeps the places of the full image and never one of the stack. It keeps only the places that the player chose. The other panels have zeros there, which are the first layout, because its places fit one size of the image only. From 480 rows on nothing changes, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `SidePanelStackTests` checks the places, the presses on each title bar and in each open panel, the rules of the table, the way to a full image and back during a selection, an aiming and a battle, the newest event in the list, the registry, and the presses on the small maps, on full images and at four small sizes. `SidePanelStackTests.Places.cs` changes the image in the real ways: a resized window, Alt+Enter, the video dialog and a restart. The battle panels have tests at 326 and 327 rows too, where the height of a closed panel is between its title bar and its smallest height. `SidePanelWidth776Tests` looks for each panel in the row of its title bar |
| oracle, scenarios, frames | unaffected. Their images have 480 rows or more |
| persistence | unaffected |

## 354. Disjunction and the sound settings fit an image lower than 480 rows, and small sliders and arrows take a finger (issue 778)

**Original.** The window of Disjunction has 430 rows and the sound settings have 400. A slider or an arrow takes a press only inside its edges. Some of them are 9 to 14 pixels high.

**Port.** Both windows use the small layout of section 347. From 480 rows on they do not change, so there is no emulation switch.

| window | on an image lower than 480 rows |
|---|---|
| Disjunction (`DisjunctionDialog`) | the window is as high as the image. The missing rows go from the map, which still centers the place, and then from the list. The list shows 7 enchantments at 393 rows and 6 at 372 and 360. At 320 rows it shows 6 too, and the map gives the rest |
| Sound settings (`SoundDialog`) | the window is as high as the image. The two lists of songs lose the missing rows, and the free rows below the sound options go. On an image lower than 360 rows the ornament below the title goes away and the rest moves up, so the options and the lists keep their rows (issue 788) |

For a finger, on an image of any size, the small sliders and arrows of these windows have the larger area of section 348. The mouse has no such area. The nearest control gets the press, and a control under the finger keeps its own.

| window | controls |
|---|---|
| Disjunction, sound settings, power distribution (`PowerDialog`) | the sliders |
| Relations (`RelationWindow`), automatic battle (`FastBattleWindow`) | the sliders of an offer, the sliders of the position and the speed |
| Unit (`UnitWindow`) | the arrows of the units and of the items on the ground |
| Found items (`ItemsFoundDialog`), Cosmagic Surgery (`CosmagicSurgeryDialog`) | the arrows of the items and of the faces |

A scroll bar has no such area, because a finger that moves over the list or the text beside it scrolls too.

| layer | handling |
|---|---|
| product tests | `SmallDisjunctionWindowTests` and `SmallSoundWindowTests` check the places, the presses and the scroll position at five sizes. `WindowTouchAreaTests` presses beside each slider and arrow with the mouse and with a finger, on a full and on a small image |
| oracle, scenarios, frames | unaffected. Their images have 480 rows or more, and their pointer is a mouse |
| persistence | unaffected |

## 356. A map that lost a middle level opens (issue 687)

**Original.** `TMapContainer.RemoveLevel` takes the level out of the list, and the other levels keep the numbers that they stored. A map with the levels 0, 1 and 2 that loses level 1 has the levels 0 and 2 in its file. A place names its level by the number, and the game uses that number as an index into the list. The port refused such a file, because its own document needs the numbers 0 and 1.

**Port.** The import of an original file gives the levels the numbers 0, 1, 2 and so on in the order of the file (`LevelRenumbering`). Every member that names a level follows: the coordinates, the paths, the passages between levels, the storms, the enchantments of cities, the groups of the computer players, the event logs and the orders. The schema says which members hold a place, so the import has no list of its own. It does the same for the map inside a campaign.

A place on a level that the map does not have becomes no place, and a path with such a step becomes empty. The same holds for a number that two levels have. The import reports each one with its member and does not guess. `aowconv` prints the report, and the game writes it to `openaow.log`. A map with the numbers 0 to n in order does not change. A place that names no level in such a map stays as it is.

The view of the map and the views of the players are no numbers of levels. They are positions in the list (`THSMap.GetMapLevel(FViewL)`, `HSMAP.PAS` 677), and a file without the level has the position in its own shorter list. So the import leaves them, and they show the same level as in the original. A view past the last level is lost: the map shows the first level, and the player gets no view.

`MapContainer.RemoveLevel` of the port does the same to a map in memory (`LevelMove`). A view there is a position in the list from before the removal, so it moves with its level. It is a step of editing and not a move in a running game. An own document does not change its format.

| layer | handling |
|---|---|
| product tests | `LevelRenumberingTests` takes a level out of a real save with the code of the port, because no file of the original editor with this fault is at hand. It opens the file, moves each member with a place, reads the report for a number of two levels, and plays on after `RemoveLevel` |
| oracle, scenarios, frames | unaffected. The maps of the game have no gap |
| persistence | unaffected for a map without a gap. A map with one gets an own document with the new numbers, and its export has them too |

## 357. The check of e-mail keeps the interval of the settings (issue 767)

**Original.** The settings hold an interval in minutes. `TPOP3Dlg.DlgUpdate` (`AoWPOP3Dlg.pas` 135) computes the delay from it and writes 150 over it on the next line. So the game checks every 151 updates, which is 5 seconds, whatever the settings say.

**Port.** The computed delay stays. One minute is 1,800 updates. An interval of 0 minutes checks once per second. There is no emulation, because no recording checks e-mail.

| layer | handling |
|---|---|
| product tests | `PbemDialogTests.TheChecksKeepTheIntervalOfTheSettings` counts the updates to the next check for 0, 1 and 3 minutes |
| oracle, scenarios, frames, persistence | unaffected |

## 358. The box on the small map and the view of the map show the same place (issue 785)

**Original.** A press or a drag on the small map moves the view to 33 pixels for each hex, and a hex has 32 (`TSWindow.ScannerChangeTileBox` in `AoWSWindow.pas` line 96, `TTCScanner.ScannerChangeTileBox` in `AoWTCScanner.pas` line 43). The view lands `(column + 6) / 32` hexes too far to the right and too far down, up to 4 on a large map. The small map of a battle leaves out 8 columns of the battlefield at each side (`Scanner.pas` line 190), and its box counts 6. `TScanner.Draw` draws the box with two rows more than the view has. The way back divides by 32 and leaves the rest of the pixels out. The view of a battle also moves the box of the world map. After a battle the small map of the world leaves out 8 columns at each side, because it gets its map back while the battle still ends (`TScanner.SetMap`). It lacks its last 4 columns until the player looks at another level. The title area of the small map of a battle reaches into the first two rows of the map, so a drag that begins there moves the window too (`TAOWWindow.CheckMouseDown`). The editor has the correct step: it centers the view on the hex in the middle of the box (`ScannerFlt.pas` line 196).

**Port.** `Scanner.MoveView` centers the view on the hex below the middle of the box, and `Scanner.ShowView` puts the box around the middle of the view. Both windows, the map window and the scrolling use these two methods.

| case | port |
|---|---|
| press or drag | the hex that the small map draws below the pointer stands in the middle of the view. A press moves the view also when the box stays at its place |
| edge of the map | the view stops at the edge as before, and the box follows it. A part of the box can lie outside the small map there, because the view shows the border of the map |
| view larger than the map | the map stands in the middle of the view, and the middle of the box is the middle of the map |
| size of the box | the odd number of hexes that is nearest to the size of the view, so that one hex is in the middle. The box is drawn with this size |
| battle | the box counts from the first column that the small map draws. The box of the world map stays where it is |
| drag from the first rows in a battle | only the box moves. The window moves by its title |
| after a battle | the small map of the world shows all its columns. A small map takes its border from its own map |
| scrolling | the box follows the view with the next image. Its middle is at most half a hex from the middle of the view |

`GateSwitches.EmulateOriginalBugs` keeps the numbers of the original for the press, the box, its drawing and the columns after a battle, because the frames show the small map.

| layer | handling |
|---|---|
| product tests | `ScannerViewTests` presses and drags over 35 places of the small map of the world and of a battle at 640x480, 734x372 and 1920x1080, the corners included, moves the view in every way and compares the box, and checks the numbers of the original under the switch. `SidePanelStackTests` presses the box that is drawn |
| frames | unaffected. The renderer runs with the switch |
| oracle, scenarios, persistence | unaffected. No recorded run presses the small map |

## 359. An item in the hand stays in the hand when the ground scrolls (issue 782)

**Original.** The unit window remembers the slot of the item that the player holds and not the item. When the ground scrolls, the slot has another item, and the next press moves that one (`TUnitWindow.UpdateGround` and `Gnd1Change` in `AoWUnitWindow.pas`). The two arrows of the ground have the tooltip of the help button. For a hero on a field without items, `UpdateGround` leaves the arrows and the scroll position of the hero before him.

**Port.** The window remembers the item (`UnitWindow._heldItem`). `HeldSlot` is the slot that shows it now, or none while the ground is scrolled away from it.

| case | port |
|---|---|
| the ground scrolls | the cursor keeps the picture of the item, the slot that has another item now is not marked, and the next press moves the item in the hand. The item is marked again when it comes back into view |
| right button | the item goes back to its place, also when that place is out of view |
| the window shows another unit, or shows the unit again | the hand is empty, and the cursor loses the picture. The original kept the picture |
| the window closes and opens again without `ShowUnit` | the item stays in the hand, and the cursor gets the picture back. The ground shows the field where the hero stands now |
| the hero no longer reaches the item | the hand is empty, the cursor loses the picture, and the button that uses a scroll is hidden. Each opening and each update of the window asks whether the item is still on the body of the hero, in his backpack or on the ground of his field. The hero can walk away or die, the player can use the scroll, and another hero can take the item |
| somebody took the item of a slot after the window listed it | a press on that slot changes nothing, and the item in the hand stays there. The original exchanges the two items at any distance |
| tooltips | "Shows the previous items on the ground." and "Shows the next items on the ground." The embedded PO files give them in the five languages (section 361) |
| a field without items | both arrows are hidden |

No recorded run opens the ground of a hero, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `SmallUnitWindowTests` takes an item from a ground with 13 items, scrolls and moves it, with the mouse and with a finger, on a full image and on a small one, and it shows a hero with items and then one without. It takes the item in the hand away from the hero in each of these ways and counts the items afterwards. `TextCatalogTests` reads the tooltips in five languages |
| forms | the generator writes the two new tooltips, and every other text stays as in the forms of the original |
| oracle, scenarios, frames, persistence | unaffected |

## 360. A new owner ends the looting of a city (issue 677)

**Original.** `TCity.SetPlayer` (`City.pas` 1092) ends a running migration when the owner of the city changes, and it lets a looting run on. A city that a player captures in the middle of a looting is razed for the new owner, who did not order it. The cancel of the migration comes after the change and pays the relation points back to the owner of the city. So the new owner gets points that the old owner paid.

**Port.** Each change of the owner ends a looting as it ends a migration: a conquest, an offer to join, a spell, a rebellion, armies of two players in the city, and a player who leaves the game. The cancel pays the player who gave the order (`ProductionSettings.Player`), and the new owner gets nothing and loses nothing. He finds an empty queue. An order that waits in the queue has cost nothing, so it goes without a payment. The word "looting" over the city asks the city (`CityOverlayHexSprite.ShowsLooting`), so it goes with the order and comes back after a load.

A finished looting costs 10 relation points: 30 at the start, and the razing gives 20 back. This is the original, and the port keeps it.

`GateSwitches.EmulateOriginalBugs` restores the running looting, the payment to the new owner and the stored word.

| layer | handling |
|---|---|
| product tests | `Issue677LootingTests` changes the owner on both days of a looting and of a migration, with a save and a load in between, with a player who leaves, and with an order that waits. It also reads the 10 points of a finished looting |
| oracle, scenarios, frames | the original rule stays behind the switch |
| persistence | unaffected |

## 361. Exit to Desktop and the translations of the port (issues 535 and 536)

**Original.** The third item of the End menu on the world map reads "Exit to Windows".
The game translates that line from the form dictionary.

**Port.** The item reads "Exit to Desktop" on every platform. Its position and action stay
the same. The game looks up the line in its embedded PO file for the selected language.
The same files translate "Website" on both Help menus (section 346), "Decrease" and
"Increase" on the touch buttons (section 350), "Description" and "Spheres" on the
unit tabs (section 351), and the tooltips of the two arrows of the ground (section 359).

`texts.md` section 4 has the order in which the game looks for a text. The English
file gives the resource string `Undead(plural)` its display text "Undead" even when the
dictionary is closed. No rule reads these labels, so there is no emulation switch.

The messages of the port have the language of the game too: an error that the game went
on from, a picture that could not be drawn, objects left out of a load, a file or a save
name that is refused, lists of heroes and items and scenario sets that do not load,
network play and e-mail that are not available, the messages of Check E-mail, and the
refusals of section 342. `PortMessage` looks a text up and fills in its values. A value
has a number (`%0:s`), so a translation can put the values in another order. A message is
one text and never a sentence built from parts. A lookup that fails, or a translation whose
values do not fit, shows the English text and throws nothing. Values that do not fit the
English text either leave its numbered places as they are, with one line in the log. This holds also before the
texts are loaded and during a start that fails. `openaow.log` gets the English text of an
error. Only its copy of a message that the game showed in a message box has the language of
the message. A reason that comes from the reader of a file inside such a message stays
English.

The sentences that a host shows when the game starts or stops have the language of the game too (`HostText`): a start that
failed, damaged files of the game or of the player, folders that cannot be made, and the sentence after an error that ends
the game. A phone shows these sentences in a message box too. Its import screen, which asks for the game files and reports a
failed import, uses the language of a start that saved none (`texts.md`). A failure before the settings are read uses that
same language. The lines of the command line stay English.

| layer | handling |
|---|---|
| product tests | `TextCatalogTests` measures the three menu lines, the small unit tabs and the touch buttons in both windows in five languages, and it reads the two tooltips. `FormListLanguage780Tests` checks the exact places of the menu lines. `PortMessageTests` checks the values of each translation and the failures of the lookup. `PortMessageFitTests` measures the messages in the message dialog and the file dialog at four sizes. `RefusalTextWidth733Tests` measures the refusals in five languages. The tests of each window read one message in German |
| forms | the original form keeps its wording. The generator emits the constants of the port for the three changed lines and the two tooltips |
| localization | the original dictionary rows and their lookups stay the same |
| persistence | unaffected |

## 362. A command on a finger press needs a completed tap (issue 789)

A finger sends a left press when a tap ends or a drag starts, and a right press for a hold. The press carries its source (`ShiftStates.Finger`) and the completed tap carries `ShiftStates.Tap` too. A command on press accepts a mouse press or a completed tap (`AllowsCommand`). The second tap of a pair counts. The cursor on the screen does not decide where a press came from.

This covers ending or cancelling a turn on either map, the items of a menu, automatic battle, Guard, repeating a production queue, inventory slots that move or swap items, an ability on the unit banner and an ability in the unit panel of a battle. It also covers skipping a splash, the intro, the campaign introduction, the new turn message, the pyre and a page turn in a book.

Ordinary selection, focus, scrolling and sliders still take the press. A hold still opens right-button help and popups. A button that clicks on release keeps that rule.

A finger that starts a drag on the track of a slider or a scroll bar takes the grip (`ScrollBar.TakeGrip`). A start on the grip keeps its distance to the finger, and a start beside it brings the middle of the grip to the finger. In the original such a press is one step toward its place, and the drag after it does nothing. The grip of the power distribution is six pixels wide, so a finger rarely hits it. A tap on the track, a mouse, a trackpad and a start on an arrow at the end of a bar keep the step.

The place of the grip and the position come from one pair of functions (`GripScale`) for the drawing, the press and every drag. The first position is at the start of the track and the last one at its end. The original divides by other numbers: the last positions of a slider share the end of its track, so a press there gives 93 of 100 for the power distribution, and a slider that starts at 1, the chance of a disjunction, draws its grip beside its place and jumps when a drag begins. `EmulateOriginalBugs` keeps that arithmetic. A bar tells a change only when its position changes. A window, a panel or a menu that goes away lets go of every press inside it (`UIComponent.ReleasePress`), so nothing stays held when it opens again.

| layer | handling |
|---|---|
| product tests | `TouchCommandTests` sends gestures and mouse clicks to both turn buttons, the End menu, automatic battle, the unit banner and an ability in the unit panel of a battle. `SmallSetupWindowTests` and `TouchGesturesTests` cover value selection and cancellation. `FingerGripTests` drags sliders and the bar of a list |
| oracle, scenarios, frames | their mouse presses keep the original behavior |
| persistence | the source travels only with the input event |

## 363. Another program plays a human seat, and the player watches it (issue 229)

**Original.** A seat belongs to a human player or to the computer players of the game.

**Port.** An addition that is off by default. Another program, for example one that asks a language model, gives the orders of one human seat. The classic computer players do not change. Without the option no code of this section runs.

| part | what it does |
|---|---|
| option of `OpenAoW` and of the headless host | `--model-seat NUMBER --model-files FOLDER`, both or none, `--model-wait SECONDS`, and `--model-last-day DAY` for a match with a limit (`SeatRequest`) |
| view (`SeatView`) | the turn as text: the goal of the scenario in the words of the game, day, treasury, the news, the towns with the units that they can build, the foreign armies and the places that the seat knows, and for each own army its units, the six neighbors, the places to go to and the attacks. The unit that the seat must not lose has the word Leader. On a map that takes the leaders away the first line says so, and that the seat loses with its last army. What an offer names comes first, then the nearest, and the rest is a count. The order of the lines is the same each time. A view keeps to 8,500 tokens, see **The length of a view** |
| scout (`SeatScout`) | looks at the map before each frame, also in the turns of the others, and keeps what the seat saw (`SeatSightings`). Everything about the others in a view, an offer, a route and a refusal comes from there |
| offer (`SeatOffer`) | one legal order with a handle such as `S3.1`, `S3.wall`, `S3.up`, `S3.install.2`, `S3.stop`, `A92.rebuild.P5`, `A92.6`, `A92.go.P2.risk`, `A92.go.P2`, `A92.attack.E1`, `A92.talk.P2`, `A92.search.P7`, `A92.pick.I1`, `A92.take.P2`, `A92.stop`, `A92.dismiss.U45`, `H5.level`, `R.16`, `M.25`, `C92.17.U92`, `C92.31`, `C92.stop`, `D7.yes`, `L10.peace.G100` or `END`. An offer is valid for its view only, and the name before the point stays over the days: a town has the number of its place, and an army has the id of its oldest unit. The orders are: build one unit, move one step, go to a place, attack, talk to independents, search a place, pick up items, give a group a goal, stop a way or a goal, hire a hero, spend the points of a level, choose the research, split the power, cast a spell, prepare one or give it up, dismiss a unit, answer a proposal, make an offer to another player, surrender, end the turn. An order for an army takes chosen units or the whole army. Only an attack or a search starts a fight |
| reply (`SeatReplyDocument`) | JSON with `request`, `orders` and `why`, and `notes` when the program has new ones. An order for a level has `choices`, and `usage` tells the calls, the tokens and the cost of the program for this reply alone, without the replies before it. Unknown properties, a wrong request id, a unit with two orders and an order after the end of the turn refuse the whole reply, and nothing of it runs. A name that the view does not have refuses its own order alone (`SeatUnknownOffer`): the others run, the end of the turn in the same reply waits, and the next view says it on the same day. A reply with nothing else than wrong names, or with these and `END`, is refused as a whole |
| play (`SeatPlay`) | checks each order again at the moment when it runs. The receipt says accepted, running, done, refused, stopped or cancelled, with the reason. After an order that fails, the orders of the same army or city and the end of the turn are stopped |
| files (`FileSeatExchange`) | the game writes `request.json` (format `openaow-seat-1`: state, text, view, offers, receipts) and reads `reply.json`, which it renames to `reply-read.json`. Each side writes another name first and renames it, so nobody reads half a file |
| journal (`SeatJournalEntry`) | each request with the text of its view, each refused or accepted reply with its orders and the reason, each change of an order, in the order in which they happened. An order names its units by their permanent ids. A replay, a save and a report after the game read the same entries |
| result (`SeatResult`) | `result-N.json` in the folder when the match ends, and `seat-result.json` beside the day saves of the headless host: the outcome, the score, the days, the towns, the units and the gold of each player, the replies and what they cost. `usage` is for the replies that the game took, `refusedUsage` for those that did not fit the open request, and `unusedUsage` for those that came too late, twice or for another game. The sum of the three is the whole cost, also when the other parts of a reply were broken |
| store (`FileSeatStore`) | the journal as `journal-N.jsonl` in the folder, one file for each play, and a companion `<save>.seat.json` beside each save |

**What the seat remembers.** A site (`P`) and a foreign army (`E`) get a number at the first sighting and keep it. The text has three cases: `seen now`, `last seen day N` with the state of that day, and `only on the explored map` for a site that the seat explored and never looked at, with an unknown owner. The seat sees a field when the screen shows it without fog, and it sees a unit that it detects. An army that leaves the sight stays at its last field. When the seat sees that field without the army, the text says that it went away, and three days later the army is forgotten. A last sighting on open land is forgotten after 14 days. One in a town or a holding stays until the seat sees the place again. An army is over only when the seat knows it: its units fell in a battle that stands in the event list of the seat, or they stand in another army that the seat sees. One battle says something about the units that fought in it and about nobody else (`SeatScout.FindMissingUnits`), so another army of the same player that falls at the last field of an army out of sight does not end it. When only a part of it fell there, the rest stays. An army that the seat meets at such a field is the remembered one only when a unit of the same kind or the same hero stands there. Otherwise it gets a number of its own, and the remembered one went away. Each other army that leaves the sight stays with its last field, its day and the units that are left of it. A journey that stopped for an army that is over says what became of it. An own site that the seat loses out of sight stays in the list with the day of the loss and an unknown owner, because the list of its own towns tells a player that it is gone. The number of a foreign army belongs to its units. Each look at the map matches the armies in sight with the older entries, the pair with the most shared units first, and each number goes to one army at most. Which object of the game holds the units counts only between equal pairs. So the larger part of an army that splits keeps the number, and two armies that swap their units swap their numbers. An army that comes back into sight keeps its number when it stands where the seat left it, or when the same hero is in it. Between several candidates the field counts first, then the kinds of the units, and the hero last. The record also holds the terrain as the seat saw it last, because a route reads it.

**News.** One line tells what the event list of the player window gained since the last view (`SeatNews`), in the words of that list and with the players and the place that the list shows for the entry. Losses come first, then relations, harm, gains, finished work, and the events of the others. The line holds 12 events at most and says how many more come in the next view. An event counts as told when the seat answered the view that showed it. A view that got no answer told nothing, also when the game ended the turn of the seat. An event that no answered view showed stays news for three days (`SeatNews.NewsDays`). An own army whose oldest unit fell, or that joined another one, has another name from then on, and the line starts with it: `A92 is now A104`. An event about an army that the seat does not detect is left out.

**What a player sees before a click.** A relation follows the name of a player: war, peace, alliance or no relation yet. An attack on a player without a relation says that there is no war yet. The attack itself changes no relation in this game, and the other side decides what follows: only `Diplomacy.pas` calls `SetDiplomaticRelation` in play (838, 849, 863, 894, 1026, 1048), and the attack in `MoveT.PAS` (2504, 2801) does not. A field that harms the units has the word of its picture (`Fire`, `Poison Cloud`, `Poison Plant`, `Holy Ground`, `Unholy Ground`) and the numbers of these units, at a step, at an attack and at an army that stands there. The receipt of an order repeats the harm that the event list shows for it. An independent army or town is `ready to talk` when the cursor shows a talk over it. The rule of the cursor is asked only for the units that the seat detects.

**Carriers.** An army with a ship or another carrier goes over fields where the others cannot go alone. Such an order says which unit has to come along. Without that unit the order is refused, and so is an order for the carrier alone while the others stay on a field where they cannot stand.

**Ways.** A route (`SeatLand`) follows the rules of a move of the game: the movement table of the group, one day after the other, bridges, caves, teleporters and ships. A cave, a teleporter or a bridge is open when the seat knows the ground at both ends. It knows only the terrain, the sites and the armies of the record. A field that the seat never saw is closed, and `U` names the fields at the edge of that land. Each line of a way gives the day of the arrival and the field where the group stands tonight. `reach` names the hostile armies that can walk there, or to an own town or holding, over known land before the next turn of the seat. An army that the seat saw up to three days ago counts with the movement of all days since. `unseen` counts the fields within 10 steps of it that the seat does not see now, because that is about the walk of one day. The text never calls a field safe, and it says that no `reach` covers only these armies.

**Ice.** Natural ice stays until a storm of fire melts it. Magic ice glitters and melts: the ice of a spell after 2 to 4 days, the ice of a path of frost after 2. The turns of its maker count, and a unit that stands on it then and neither swims nor flies is lost (`FrozenWaterHexSprite`, `Army.ValidateTerrain`). Nobody is lost when a unit that carries the others can stand on the water, and below the surface the ice stays under an army (`Army.PAS:3063`). A player does not read the days on the screen, so the view does not tell them. The seat knows when it made its own ice (`SeatIce`), and the shortest time of the rules gives a sure bound: ice of day D is there at the end of day D and cannot melt before the turn of the seat on day D+2. Ice of somebody else or of unknown age has no bound. The line of an army on ice says first which ice it is, the day of the bound, and which units drown. A living unit with a path of frost renews the ice under its group at each turn and freezes the six fields around each field that it leaves, so the search of a way lets such a group go over any water (`SeatLand.Search`). The line of its group names the unit and the day that counts after its death.

Ice is a bridge, so a way goes over it and a plan counts the nights. A day of the way ends on magic ice only inside the bound. When the cheapest way, walked as far as it goes each day, has another night on such ice, a second search takes its place. It knows the day and the movement that is left at each field, lets the units wait on a safe field for the next day, and finds the soonest way without such a night: the units wait on the shore, go to a narrow place, or go around. That way has the plain handle. When the cheapest way is sooner, or when no way is safe, the view offers it as the same order with `.risk` at the end of its handle and gives the day, the field and the units that drown. A safe way loses no unit. Ice on it can still melt before the units get there, and then they stand on land and look for a new way. One function finds the way for the line of a town, the line of an army, the order and the goal at the end of the turn (`SeatLand.FindWay`), so the same order has the same handle everywhere. The order without that word is refused, and a goal on its way stops for the same reason. A fight without a winner and a talk without an agreement leave the units on the field beside the target, so that field counts for the night as well. An attack, a talk or the taking of a guarded place from ice that can melt needs the word too, unless a field without ice beside the target does it. Ice under the leader stands before all other dangers. A storm of fire on an army on ice says that the ice melts and how many units drown. Freeze Water has a purpose of its own (`SpellPurpose.Bridge`): the view aims it at the water between an own army and land without another way, names that land and the nearest place on it, and says until which day the way is sure. One sentence explains magic ice, in a view that names some.

**Orders that last.** An order to go walks step by step. It stops when a hostile army that the seat did not know comes within 8 fields, or a known one comes nearer, when the way is blocked or more than two days longer than planned, when the target has another owner, and when a unit is missing. A place that the seat lost has an unknown owner, and a look at the new one is no other owner. What does not fit into the day goes on when the seat ends its turns. A stop on that way keeps the turn open and gives a new view. Another order for the same units ends the journey. Each journey has its own line and its own handle, also when several of them stand in one army. The view repeats a stop until the seat answered a view that showed it. A player who takes over in the middle of the end of a turn leaves each journey where its units are.

**Groups.** A group is its units (`SeatGroup`), and its name is the id of the oldest one. The own armies of a view, the foreign armies and the journeys use this one type. It says how many units two groups share and whether an army holds the whole group. No field, no army object and no position in a list belongs to the identity. A record that comes from a save in the middle of a walk takes the field of a journey from its units.

**Goals.** `take`, `hold` and `explore` are orders for many days, so that a program gives one goal and not ten steps. The order itself moves nobody. Each end of the turn works on every goal (`SeatGoals`). `take` walks beside a town or a holding and attacks who is in it until the place belongs to the seat. `hold` walks to a town, a mine or another holding of the seat and stays. `explore` walks to the nearest edge of the unknown land and then to the next one, also on the same day, and ends with a reason when no edge is left. A goal keeps the turn open once a day, with the reason, when a hostile army comes near, when the way is not possible, or when more units stand in the place than the last answered view showed. The next END goes on with it. So nobody attacks a garrison that no view showed. A goal belongs to its group. After a loss or a split the largest part carries it on without a stop. An order for some of the units leaves the goal with the others when they are at least half of the group, and ends it otherwise. Units that join an army do not join its goal. One line per army names the goals that it can get (`goals to choose`), and a group with a goal has a line with `stop`. The line of an army says which of its units have no order and stay, because a model took the goals to choose for goals that work, and waited ten days for an army that stood still.

**The end of a goal.** A goal ends when it is reached, and when its reason does not go away by waiting: no unit of the group breaks the wall of the place, gets over it or hits somebody behind it, no way over known land leads there whoever stands on it, a treaty protects the owner, the place is razed or gone, or no edge of the unknown land is left. It also ends when the same thing holds the group up on three days in a row, such as an army on the only way, units that are not together, a battle without a winner or too little movement for the attack. An enemy who comes near, more units in the place and a new hostile owner are questions: the next END goes on past them, and they do not count. The turn stays open once for a goal that ends before it is reached. A goal at a wall that no unit gets past ends with the first assault, with the words of that battle. The line of the town says it before. The next view has a line for each goal that ended, with the goal, the group and the reason, also when nobody of the group lives, when another order took most of its units and when the seat ended it. The line stays until the seat answered a view that has it.

**A goal that ended for good.** Such a goal is not accepted again on the same day for the same units, or for some of them, and the same target. The refusal names the reason. The view still offers the goal, because other units, or these units with others, can have a way or a weapon that the first ones lack. The end of the turn in the same reply goes on past that refusal. What a program does in place of it: it gives the units another target, adds units that break or fly over the wall, asks for peace or war first, or leaves the units where they are and sends `END`. The goal is accepted again on the next day, and on the same day when its reason is gone: the wall fell, the place has another owner or nobody in it, the treaty is over, or a way is known now. A goal that ended after three days with the same obstacle is accepted again at once, and it has three new days.

**The length of a view.** A view has a limit of 8,500 tokens, counted as its bytes in UTF-8 divided by three (`SeatView.FitPage`). The limit is for the lines of `view`, and a program sends only these to its model. Each handle of `offers` stands in the lines with what it does, so the list of the offers is for the program itself. The other way round each word of a view that reads as a handle is one of its offers, and a test holds that. The receipts in `lastOrders` and the reason in `refusedReply` come on top, and they are short. The count is an estimate. Names, numbers and handles have fewer bytes for each token than a sentence, so a large view has up to about 11,000 real tokens, and a program that has a hard limit counts with the tokenizer of its model. A longer one leaves things out by one ranking across all of its lists, by what they are worth for the decision of this turn (`SeatUse`, `SeatViewDetail`). This goes out first, one step after the other: the units of a town that builds the same as an earlier one, whose handles stay, then bags of items, places that pay nothing and foreign armies that reach nothing of the seat within three days, then the works that a town seldom needs, then the towns that no army reaches, then the steps of ways. After that come the own armies that work on an order without news, the third way of an army, the other places, the facts of the other players, the second way, the facts of the places and the last way. The last lists to go are the towns in reach, those with strong guards before those that an army can win, and the foreign armies that are near. Only a view that is still too long loses the offers to install a unit. With less room a danger names fewer orders of each kind. An army that lost hit points or a unit since the last answered view, or that stands on a field that harms it, has news and keeps its full line. The others share one line with the handle that ends the order, the place and the order, and the end of the order brings the whole text back. What another line names stays. Questions, proposals, the other players, stops, goals that ended, the threats, the own towns, the line of each army without an order with its attacks, its talks and its goals, and the ice always stay. Only the lines that always stay can go past the limit, in a state with far more idle armies than the 60 of the test. Each list that is not complete ends with the count of the rest, the items on the ground and the new names in the news too.

**Items on the ground.** A bag of items has a number (`I`), a place and the day of the last sighting. Its content is unknown until an army of the seat stands on it, as the panel of the game shows it only then. A way leads to a bag, and `pick` takes the items when the army stands there. The line of an army gives the free places of each hero. The items go to the heroes by the rule of a search, and the receipt names who has each one.

**Questions at the start of a turn.** A hero who asks for gold, the level of a hero, the first research and a proposal of another player are lines of the view with the facts of their windows, and no window opens for them while the program plays. The hero has his price, his class, his level, his values and his skills. The level has its points and each ability with its cost, and the reply lists the numbers of its choices. When the points do not pay for all of them, nothing is spent. The research has the cost and the days of each spell. One spell runs at a time, so a second one in the same reply is refused. The proposal has its words, its gold and its mana, and the relation to the sender. No answer leaves the question open, which is what the headless host does without a program: the hero leaves when the event is over, the points wait, nothing is studied, and the other player takes his proposal back at his next turn.

**Other players.** Each player whom the seat met and who still plays has a line `L` with what the diplomacy window shows: his name and race, the relation and its first day, what his race thinks of the seat, and his relations to others whom both met. Then come the last three offers of 10 days between the two, with the answers. The event list forgets them after three days, so the record of the seat keeps them (`SeatSightings.Proposals`). The offers are actions of that window (`SeatDiplomacy`): peace and an alliance, plain or with 100, 200 or 350 gold or mana, a gift of 100, a declaration of war, and the end of an alliance. The window gives no place away, so no offer does. Its threat, its message and its suggestions about a third player are not offered. The gold and the mana leave at once and come back after a refusal. The answer comes in the turn of the other player, and no window opens for it. A seat makes one offer to a player each day, and nothing else closes an offer. A computer player follows more rules: he stays with a refused peace for 8 days unless the seat is in his list for peace (`OfferPeace.AnswerAI`), he makes no alliance before day 11 or within eight days of a change of the relation (`AIPlayerControl.CanProposeAlliance`), and he never ends a war that the scenario starts with. The window shows none of these rules, and a person follows none of them, so the seat states none of them as a fact. An offer that lapsed reads "no answer" and not "refused".

**What a place pays.** Each place in the view says what it pays for each day: gold, power or nothing (`SeatPay`). An own place has the number of the game for today. Any other place has what the seat gets once the place is its own and has no work, which is a quarter more than with work for a town and a guild (`PlayerStructure.PayWithoutWork`). For a node the spheres of the own leader give the number, and heroes add nothing (`Player.GetSpherePicks`). The number comes from the last look at the place and stands in the record of the seat (`SeatYield`), with the price and the days of a rebuild. Nothing that happens out of sight changes it. The word about stands where such a change is possible: at a town and a farm, which can lose crop fields. A town or a farm that the seat knows from the map alone has the words pay unknown. In the list of the places it stands behind those that pay and before those that pay nothing. A save of an older build has no such record. Then the towns and farms are unknown until the next look, and the other places have the number of their kind. The rule of thumb stands once in the text that explains the words.

**Towns in reach.** The line of each town that is free or hostile names the own armies that can be there, the soonest first, with the day, the leader, the strength against the guards that the seat knows, and whether somebody in the army gets past a wall (`SeatTownReach`). The nearest towns come first. The line says nothing about what is wise. An army that stands in an own place has `hold` for it, so a goal can keep it there.

**Walls.** The game itself answers whether units can fight at a wall. `FastBattle.ReadWallOutlook` sets up the battle of these units without running it, and asks the same rules that end a real one at once: who breaks a wall, who gets over it or through it, and who hits somebody behind it. The line of a town in reach, the line of an attack and the end of a goal take their words from it (`SeatScout.WallText`). So a stack without such a unit reads `no unit for its walls`, one with archers reads that they fight only while somebody is inside, and a mixed one how many of its units get at somebody behind the wall. The others fight only who comes out. A goal to take such a place has the word behind its name when no battle starts at all. Hidden guards change nothing, because the guards come from the record of the seat.

**What waits for an order.** A hero with a spell that is ready stands in the line of what waits until he casts it or gives it up, and the line of the spell names both orders. The line of the order `END` names the armies that have a unit without an order and with enough movement for a step. Each other state that needs a second order names that order too.

**Works of a town.** The view offers what the production window of a town or another place offers (`SeatTowns`, `SeatWorks`): the units, walls of wood and of stone, the next level of a town, the work to install a unit, a stop that gives the gold back, another race, plunder, and the razing of a place. A unit that can build offers to rebuild a razed place and is used up by it, and the leader never does that. Each has its price, its days and what it does. The view has the rare ones only while there is room. Each place without work stands in the list of what waits, also one that can build nothing now. A town builds only the units that are installed in it. The rule of the game allows others, and the window of a player has no button for them, so the seat does not get them either. Trade is no offer, because a town without work trades by itself. A list of several works, the loop of a work, a new tower or shipyard and the name of a town are no offers yet.

**Money and work.** When less than a fifth of the income stays after the upkeep, the line of the treasury says how much stays, and how much once the units that the seat builds now are ready. An upkeep above the income always stands there with its number. A town whose people are in unrest has the chance that it rebels on a day, 11 or 51 percent, from the rule that decides it (`City.RebellionChance`). The window of the town says the same in a word. When the upkeep is above the income, the line of the treasury says for how many days the gold still pays it, from 15 days on. When it does not pay the next day, the line says what follows: each such day lowers the morale of all units by 5, and units with a morale of 40 or less desert (`PlayerControl.cs`, `Army.UpdateDesertion`). The line of an army names these units. A player sees their morale in the panels. A town without work that can pay for none of its units says that it stands idle and what the cheapest one costs. In those 15 days the line also offers to dismiss up to three units, the ones that fight least for their upkeep first, with the gold that each saves. A hero and the last unit of an army are not in that list, and a dismissal that an earlier order of the same reply left with the last unit is refused. The unit leaves as with the button of the unit panel, so it can stand near by as an independent army afterwards (`SeatTreasury`). A later order of the same reply for the whole army goes without that unit.

**Spells.** A line `Magic` shows the mana, its income and upkeep, the enchantments that run, and the split of the power between mana and research in five steps. Each own hero who casts has a line `C` with his casting points of the day. Then the view offers up to six casts on the map, at most two of one purpose, each with its target, its price and the text of the spell book (`SeatSpells`). Each spell class names its purpose (`SpellPurpose`), and the purpose finds the target and the place in the list, so no list of spell names exists. The purposes are in this order: bring the group of a hero away from a stronger enemy, home or anywhere, harm an enemy, heal, help a town, look at unknown land, summon, strengthen a unit, harm a town of an enemy, an enchantment of the realm, and close the way of an enemy. An offer exists only when the game allows the cast now: the spell book, the mana, the casting points, the range, the target, and one of each enchantment. An upkeep needs mana for 10 days, and a storm needs 4 fields between its target and the own units. An enemy is everybody whom the seat attacks without breaking a treaty, independents too, and the armies of players come first. A cast is over when the hero has cast (`PlayerMagicControl.SpellCast`), whatever it cost. Every target is an own unit or place, or a foreign army or town that the seat sees at this moment. What the seat does not see changes neither an offer nor a refusal. A spell that needs more casting points than the hero has today is offered as a preparation of at most 8 days, as the window of the game does it. The mana is paid at once, `C92.stop` brings it back, and the view offers the cast again when it is ready. The cast takes the target from the order, so no window asks for it. The line `Magic` also names up to three known spells that only lack mana, with their prices. They come from the same test as the offers, so each of them has a target now. Without offers stay the spells of the purpose `Other` (Dispel Magic, Cosmagic Surgery, Disjunction, Freeze Water, Level Terrain, Raise Terrain, Rejuvenate, Cloud of Ashes, Watcher, Conceal Area, and the two that bring a hero back), and the end of a running enchantment. A spell in a battle stays with the fast battle.

**Notes.** A reply can hold `notes`, the own plan of the program. They come back in each view after the head, over a save and a load too, until a reply brings new ones. More than 400 characters are cut, and a line break or another control sign becomes a blank.

**Sums of the dangers.** For the leader with his town, and for each other own town with an army, a line `Danger` adds up the hit points and the attack of the armies that can arrive within two days, and compares them in words with the own units there (`SeatDangers.SumLines`). It counts the same armies as `reach`: seen now or in the last 3 days, hostile, with a way over known land. Independents have a sum of their own. One that stood still since an earlier day is not in the line, because most of them guard their place, and `reach` still names it. One that the seat ever saw on another field counts for good (`SeatContact.StandsStill`). When about as much can arrive as stands there, or more, the line ends with the orders of the same view that answer it in time (`SeatAnswers`): an attack on one of these armies, a spell on one of them, a spell that brings a unit to a hero who stands there or takes him away, an own army that can be in the town within two days, walls, and up to two units that the town builds in that time. It names each with its days and gives no advice. The first line of a view says what the death of the leader costs and that the army around him fights with him, and no more. An army in sight or a newer sighting with the same player and the same units takes the place of an older sighting, in the sums and in `reach`, and the line of the older one says `perhaps the same army as E7`. A place without a known danger stands in one short line with the others, and each place says when unknown land is near.

**The end.** `SURRENDER` gives the game up. It is the only order of its reply. A match ends with a victory or a defeat as the game decides it, with that surrender, or after the day of `--model-last-day`. The view says the last day in its head. The score is 1 for a victory and 0 for a defeat or a surrender. At the limit it is the mean of two shares among the players who are still in the game: the share of their towns and the share of the value of their units. What a player who is out still has on the map does not count. The result is written in one step, so a reader never finds half of it, and a write that meets a reader repeats for a second. A window that closes when the match is over and the map runs no more frame writes the result first. One that closes before the end writes none. The journal keeps the limit, so a loaded game has it too.

**A player without a leader.** The rule is for every player, with and without this option. The original reads the leader of a player without a test in its list of research, its magic nodes, its spell book and its diplomacy, and faults without one. Only its map editor gives a player a leader who has none (`Player.PAS:865`). The port plays on: such a player has no spheres, so the spells of a sphere are closed to him and a node of a sphere gives him what it gives to a leader without that sphere. The spells of no sphere are open, because a leader without a sphere has four picks there (`Hero.PAS:2800`). The windows show his name and leave the face out. A leader whom a campaign brings to a map where the player has none stays behind, and one line of the log says so.

**Attacks.** An attack names an army that the seat sees, or a guarded site where it sees the field of the garrison and nobody there. It is offered when the group reaches it today. The order walks beside the target, looks again, and refuses when the target left, has more units than the view showed, or is under a treaty now. The battle is a fast battle. Its receipt says won, lost, or that the target is still there, with the result in the words of the game.

**Searches.** A ruin, a crypt, a lair, a pyramid or a dungeon has a line `search` when an army stands on it and the panel of the game has the button. A way ends there and never searches. The line says what the panel tells a player: the kind of the place, that the whole army fights what is inside, and that the guards are unknown. Units that stay out have to leave first, because the battle of the game takes the whole army. A search ends with a receipt: won or lost with the units that live, or the result without a winner, each item, and each prisoner. An item goes to the first hero of the group who has a place for it, where he wears it or else in his bag, as the game does it when it hands out items (`Hero.PAS:1831`), and the receipt names him. Without such a hero the item stays on the ground, as after the OK of a player, and the receipt says so. Prisoners who offer to join get a yes, and the receipt calls it the default answer.

**Talks.** An independent army or town that is ready to talk shows its price. A line `talk` appears when the units reach it today and the seat has the gold. It names the price and who joins. The units walk beside it and hear the request of the game. When the price is the one of the view, the seat pays and the units move in, as after the yes of a player. Any other answer costs nothing and starts no fight. Price and joiners come from the units that the seat detects. When a hidden unit changes the price or the answer, the order stops with what the window said, and the views of that day show it (`SeatAsking`). The window makes no difference for a threat or a gift, because it has neither.

**Questions during an order.** The commands of these orders carry the answer, so the windows for the kind of battle, for a talk and for prisoners do not open (`EngineHooks.EventLogOpening`). The notices of a battle, of a join and of found items open in the window for the player, and the next order waits until they are closed.

The request id is the number of the play, the number of the decision and a hash of the view. Each new or loaded game is a play of its own, counted from 1 when the program starts, and a loaded play has a higher number than the play in the save. So an old reply never fits a later position or another game of the same run of the program. A play throws away a reply that lies in the folder before its first request.

While the seat has to decide, the map runs no frame. The window still draws and takes input, and the random numbers, the animations of the map and the clock of the turn do not move. A message of the map stays until the game goes on. The player can look at the map, open windows and give orders. An order of the player cancels the orders that did not run, and the next view shows the result. A save is no order and cancels nothing.

**Saves.** The save file of the game does not change. The companion holds the hash of the save, the journal, whether the player took over, what the seat remembers, and three values that the save leaves out: the seed of the random numbers outside the rules, the counter of the token events and its round. They go back once, at the load, before the map runs a frame. So no token event gets a number that another one already had. The rules draw from a seed that is in the save file, and a loaded game takes the same course by the rules. The seed outside the rules stays the one of the unbroken game only while the map runs no frame before the next decision, because the pictures of each frame draw from it. A companion of another format or version starts the memory of the seat anew, and one line of the log says which version it has. The companion is JSON without line breaks. It leaves out the text of each view whose decision is closed, and the id of the request keeps the hash of that text. The journal file holds all texts. A load reads the companion only when the hash fits. What the seat remembers (`SeatPack`) is stored as its difference from the map of the same save, packed, with a checksum. The checksum covers the packed text as it is stored and a mark of the map, and no form of the record, so a new member of the record changes nothing for an older save. A companion from before that has a checksum of its old form, which nothing can repeat, and it counts by the hash of its save alone. The checksum has to fit on the loaded map. Otherwise the save loads as an ordinary game, and the log says in one line that the seat starts anew. That is also the case for a save that `aowconv` wrote under a new name. An open request is asked again with a new id. An accepted reply keeps its orders, and only those that did not run are left. For an order that ran at the moment of the save, the loaded map shows whether it had its effect. If not, the order starts again. A way and the end of a turn go on from the field where the units stand, and a journey that walked its part of the day does not walk again. A battle ran when the event list of the seat holds one at that place since the order started, so nobody fights twice when both sides are still there. A search remembers what it found (`SeatFind`), so each prisoner joins once and each item goes to one hero. A talk is over when those who join belong to the seat, so nobody pays twice, and a step into the place that the save cut off is made up. So each order has its effect once, and a unit is paid once. The receipt of an order says what stood in the game when its token event was over: the unit of the order in the queue of the city, the units on the target field, or the turn with the next player. A later change by the player or by an event does not alter it.

**A program that stops.** The seat waits for replies at most `--model-wait` seconds on one day. The window takes 15 seconds without the switch, the headless host has no limit without it, and 0 is no limit. A paused seat is the mode to watch each order, and it has no limit. After the limit, or after a second reply that does not fit the open request, the game ends the turn of the seat. The orders of an accepted reply run in any case. One day has at most 33 views (`SeatPlay.LongestDay`), three times the largest day of the matches played so far. Then the game ends the turn of the seat without asking, so a program that repeats an order that fails cannot go on without an end. The panel, `request.json` and the journal name the reason in one sentence, and a reply that comes later is refused.

**Replay.** `--model-replay FILE` of the headless host takes a journal or a companion in the place of the program and gives each request its recorded decision. The same start gives the same token events, counters and saves. A request with another view, a request without a decision and a turn in which orders were cancelled stop the run with the reason. At its end the run names the first recorded reply of a finished day that no request asked for, and the host ends with exit code 1. When the game ended or the seat was lost, each later reply counts too. `--model-save-day DAY` writes `seat-day-DAY` at the first decision of a day, as a player saves in the middle of a turn. The headless host writes its journal to `seat-journal.jsonl` beside the day saves.

The panel in the window (`SeatPanel`) shows the state, the reason of the reply and each order with its state. A new game or a loaded one starts paused, so the orders of a reply are visible before they run.

| button | effect |
|---|---|
| Step | runs the next order and pauses again |
| Pause | the order that runs ends, and no other starts |
| Resume | runs the orders, and after a take over gives the seat back with a new view |
| Take over | cancels the rest. The player plays the seat, and no reply is open |

Only a local game with classic turns and no turn timer works. Other games run as always, and the panel and `request.json` say why no orders are taken. Every text that the player sees in the window is in `SeatText`. The texts of the command line are in `SeatRequest` and the two hosts, and the texts of the log are where they are written. The panel shows arrows, spaces and other common signs of a model in their plain form, because the fonts of the game hold code page 1252.

The headless host (`SeatRun`) has nobody at its windows. It answers each window of the seat and logs the answer:

| window | answer |
|---|---|
| notices, among them the new turn, a battle report and a learned spell | read |
| how to fight a battle | fast battle |
| a unit that offers to join outside an order of the seat, a treaty, a ransom, the places that sell something, the cave | declined |
| a spell to research, a new ability of a hero, a hero who asks for gold, a proposal of another player | no window, a line of the view |
| a message of another player | left open |
| what came of an offer of the seat | no window, a line of the view |
| password, save a game, email a game | the run stops with the name of the window in the log |

| layer | handling |
|---|---|
| product tests | `SeatPlayTests` plays the recorded reply `testdata/seats/after-the-fall-day-1.json` in the window host and in the headless host, each twice, to the same view of day 2. It checks refused replies, a reply that was left for another game, a Step that outlives its reply, Step, Pause and Take over, an order that became illegal, an order of the player in the middle, the view against changes under fog and a concealed unit, and the panel at 640x480 and 1280x720. It saves and loads before the reply and around each order to the same next save, saves while an order runs, loads a save without its companion, starts a new game between two loads, stops the program at each point, and replays a recorded run to the same files. It loads into a map that is busy and keeps the counters, changes the queue and the army right after an order, and writes and reads each kind of offer |
| product tests of the sightings | `SeatPlayTests.Sightings` compares the routes of a walking, a flying and a mixed group and a ship with the ways of the game on a fully seen map, the underground included, and walks one of each. It compares all words, offers and refusals of worlds that differ under the fog or in a hidden unit. It checks the memory, its record as JSON, a day's order that meets an enemy, a way of several days, and that only an attack starts a battle |
| product tests of the rest of the view | `SeatPlayTests.News` checks the harm of a field in the view and in the receipt, the news and their order, a lost place, the four relations, the talk against the cursor of the game for every independent army and town of a map, carriers, passages, an army that joins another one, old sightings, and the names that stay |
| product tests of the saves | `SeatPlayTests.Saves` compares the record before a save and after the load in every field, with an owner, a guard, an army and the ground changed out of sight, and refuses it on a changed map. It saves and loads after different counts of frames in a journey, in the end of a turn with a journey that stops and one that goes on, in an attack, and in a battle that leaves both sides in place. Each run ends like the one without a break, and each battle is fought once |
| product tests of the groups | `SeatPlayTests.Groups` splits, joins and swaps foreign armies in one look at the map, gives two journeys in one army their own lines, takes over in the middle of the end of a turn before and after a load, and shows an own town that the seat never saw |
| product tests of searches and talks | `SeatPlayTests.Search` and `SeatPlayTests.Talk` compare the text and the offers for a place with other guards, items and prisoners, and for independents with a hidden unit. They search with and without guards, with a full bag, without a hero and against guards that win, and they pay an army and a town. A save after each frame or each third one goes on to the same end, with one battle, one payment, and each item and prisoner once |
| product tests of a match | `SeatPlayTests.Match` and `SeatPlayTests.Goals` play on the own small map `testdata/own-maps/three-banks.owm`. They hire a hero, spend a level, choose the research, answer a proposal, pick up a bag, take a town and explore by a goal, split and join the group of a goal, and end a match by a surrender, a victory and the last day. `SeatPlayTests.Ends` ends goals at a wall, by a treaty, without a way, after three days and with their group, gives a goal again that ended for good, never ends a day, fits 60 armies, 40 towns and 200 places into the limit of a view, and closes the window before and after the end of a match. `SeatPlayTests.Spells` casts each spell with a purpose on a place that fits, prepares a dear one over a save and a load, compares the offers for an enemy in sight, in the fog and concealed, keeps the notes over a load, and dismisses a unit. `SeatPlayTests.Diplomacy` offers peace to computer players who refuse and who accept, over a load and three days of the event list, compares the offers with the relations, and changes what the window hides. `PlayerWithoutLeaderTests` plays a human and a computer player without a leader. `SeatPlayTests.Growth` turns the map to fog and then changes the size, race, walls, crop fields, owner, garrison and state of a town, a mine, a farm, a guild and two nodes, and no word of the view changes. It also compares the pay in each line with the income of the game after the seat owns the place. `SeatPlayTests.Works` gives each work of a town, and `SeatPlayTests.Ice` melts ice under armies, fights and talks from ice, and takes a town by a way around it. A save after each frame or after some of them goes on to the same end |
| oracle, scenarios, frames | unaffected. The option is off |
| persistence | unaffected. The save file holds nothing of the play |

## 364. Any language from text files, and a row for the language in the settings (issue 536)

**Original.** The language is a number in the registry, and the game knows five of them. `AoWUnit.pas` 497 picks the column of the dictionary for it. No window of the game changes it. A text without a translation stays English.

**Port.** A folder of PO files in `Text` of the user directory or of the installed game adds a language or corrects one of the five (`texts.md`). The lookup asks the exact place, an entry for the whole domain, the dictionary of the original, another place of the domain, any other place, and then the next language down to English.

- `GamePlayDialog` has a third row "Language" under "Combat" and "Movement". The controls below it move down by 30 rows, and the window is 320 rows high instead of 290. The list shows each language by its own name and scrolls after six. "OK" saves the choice, and the running game keeps its language until the next start. A message says so when the chosen language is not the running one.
- A language that does not name itself in its files has its name from a list of the port (`LanguageNames`), or else its tag.
- On a phone and a tablet the first start makes the empty folder `Text` beside `Save`, so the player sees where a language goes.
- The setting `Language Tag` names the language. `Language` keeps the number of the original beside it, with 1 for a language that the original does not know.
- A text of the rules has the permanent name of its catalog entry as its place. So two units with one English name have two translations, which the dictionary of the original cannot give.
- A broken file is not used. The game names the file and the line in one sentence when it starts, in the language of the game, and goes on. The log has the whole path and the reason. A file whose header names another language is used, and one sentence says so.
- A language folder or a file in it that the game is not allowed to read gives one warning in the log with its path and the reason. The game starts without it.
- When the settings name a language that has no readable file, one sentence at each start says so, and the game shows English.
- The names of the leaders in the setup of the players and at the start of a campaign follow the language. The original reads the preview of a map without translation, so its setup shows the English names, and the leaders keep them in the game. The port translates the names in the preview of a new map, from the dictionary of the original and from the files of a language, so the setup and the map show the same names. `EmulateOriginalBugs` keeps the English names for the comparison with the original. A map of a running game keeps its names.
- A language file that a translator passes on has a code in place of each English text, so it holds no text of the original. The game reads it like any other (`texts.md` section 11).
- Two translations of one text for one place in one file give one line in the log. The last one counts.
- A character outside Windows code page 1252 shows as a question mark, and the log names it once.
- A translated sentence with a wrong placeholder shows without its values. `Format` of Delphi raises an error there. A message of the port with a wrong placeholder shows in English (section 361).
- The check boxes "Auto" in the bar of a battle and "Guard" in the side panel follow the language. The original translates them from `AoW.mld`, and the port left them English in every language.

There is no emulation switch. English has the same texts and pixels as before, except in `GamePlayDialog`.

| layer | handling |
|---|---|
| product tests | `LanguageFolderTests` reads the invented language of `testdata/language/zz`, also in the form with codes. `LanguageRunTests` checks every form, every message, the rules, the first day of a map, the picker and its layout at every size of the image |
| forms | the recovered form keeps its controls. The row, the two moved groups and the height are a declared change of the form, and the layout has them |
| oracle, scenarios, frames | unaffected. They run in English and do not open the settings |
| persistence | the two settings. A save keeps what it kept |

## 365. The windows come back to the places of the player at the next start (issue 792)

**Original.** `TGeneral.SaveLayout` writes the places of the windows to the registry at the end and when a game closes (`AoWWinMan.pas:829`), and `RestoreWindowLayout` reads them at the start (`AoWWinMan.pas:613`). Then the display becomes active, its back surface gets its size, and `DisplayResizeBackSurface` resets the layout for it (`AoWUnit.pas:377`). So the saved places are lost at every start, although the original reads them. The registry also gets the first layout of every panel that the player left alone. The original does not save that a panel is minimized or closed. A new game, a battle and the turn of another seated player show the panels again. The Magic window notes a new place only when its size changes (`MagicWin.txt`).

**Port.** A reset of the layout that the player did not ask for ends with the places of the player. This is true for World Map, Party, Structure, Events, Battle Map, the Unit panel of a battle, and the windows Unit, Realm, Magic and Chat. A place that does not fit the image moves and shrinks until the whole window is on it. The registry keeps the place as the player chose it, so a larger image gives it back whole. When the player moves the window or changes its size on the smaller image, the new place counts, also on a small image and after a restart there. A move that the game makes to fit the image does not count. Only a drag or a pull with the mouse or a finger that changes the place is a choice (`Window.PlacedByPlayer`, issue 824). A window takes its smallest and its largest size, its alignment and the edge of the image itself, and the Party panel is cut to 400 by 432 pixels on an image with 1347 rows or more. The small layouts of the side panels and of Unit fix their places, so the player moves only Realm, Magic and Chat there. Magic notes every move.

World Map, Events and Battle Map stay closed when the player closed or minimized them, in the next game, the next battle and the next run, until the player opens them. There are two ways: their button in the bottom bar on a full image, and a press on their title bar in the stack on a small one (section 353). A panel that the stack opens by itself stays closed for the next full image. The game opens the other panels at each selection as before. "Reset Layout" in the settings menu forgets the places and the closed state.

The registry holds zeros for a panel without a choice of the player, and the setting `Panel Places Are Chosen` says so. Without this setting the places come from an older version or from the original. When two or more of the six panels have exactly the first layout of one image height, whole or cut to their largest size, they are no choices, and the panels with another place are. A single match counts as a choice. So an older choice gets lost when two panels lie by hand exactly as in one first layout, and a single panel that the player left alone keeps the first layout of its old image.

The places of the map window in the world and in a battle still get lost at each start, as in the original. There is no emulation switch, because no place of a window reaches the state of the game.

| layer | handling |
|---|---|
| product tests | `SidePanelStackTests.Restart.cs` starts the game again with the settings of the first run: each panel on a full and on a small image, a smaller image and the larger one after it, full screen, closed panels, the reset of the player, the values of an older version at four image heights, and the four other windows. It also moves Realm, Magic and Chat on a small image, and opens closed panels by their title bars in the stack. It opens every window on an image that cuts it, and presses on a title bar without a movement (issue 824) |
| oracle, scenarios, frames | unaffected. Their runs start without saved places |
| persistence | unaffected. A save holds no place of a window |

## 366. Every window over a dirty rectangle gets all of it (issue 799)

**Original.** `TAOWWinManager.InvalidateRect` takes a rectangle through the windows from below (`AOWWinManager.pas` 204 to 237). A window without a back surface, such as the map, adds it to its draw list. That list cuts off the parts that it holds already, and the walk goes on with what is left. So a window above, such as the bottom bar, does not hear of the rest, and the background that the manager drew there stays. It shows when a menu closes and a window opens in one frame, because the window moves from the place of its layout to its place on the image. Under the game settings the hidden mark of section 96 covers the gap in the original, and the port showed it since that section. Under other windows, such as the received message at 720 by 360 and the campaign map at 1024 by 768, the original has the gap.

**Port.** The walk goes on with the whole rectangle. With the switch on, it goes on with the cut one.

| layer | handling |
|---|---|
| product tests | `FirstOpening799Tests` opens the game settings from the start menu, and every window that the save can show, at 720 by 360, 734 by 372, 640 by 480 and 1024 by 768. It compares the whole image with a redraw of it, for the window and for a message after it. One test gives the bar a rectangle that the map holds in part, with the switch off and on |
| oracle, scenarios, frames | emulated. The hosts start with the switch, so the compared dirty rectangles stay cut |
| persistence | unaffected. Dirty rectangles are not saved state |

## 367. A darkened row of one or two pixels (issue 799)

**Original.** `BlendSurface555` draws an unaligned first pixel, then the pairs, then an odd last pixel. The jump over the pairs of a row without a pair goes past the last pixel too (`GFXE.pas` 8143, the label `@@pairs` at 8225), and the row after it starts too early. So an aligned row of one pixel stays as it is, and an unaligned row of two keeps its second pixel. A dialog that darkens what is below it has such a row at the right edge of the map: the map draws one column of the side panel again, because its dirty rectangles include their last column, and the darkening of that column draws nothing. The column stays bright beside the dark panel. `BlendSurface565` (8441) has no such jump. The upper and the lower edge draw a whole row again, and that one is darkened.

**Port.** A row of any width is darkened whole. With the switch on, a narrow row is as in the original.

| layer | handling |
|---|---|
| product tests | `NarrowBlend799Tests` has rows of one to six pixels at both alignments with the switch off and on, and the hash of the original loop with it on. `BlitterTests` has the hash of the port |
| oracle, scenarios, frames | emulated. The hosts start with the switch |
| persistence | unaffected |

## 368. The map takes the rows of a window that the player moves away (issue 799)

**Original.** The Realm, the Magic and the Chat window open under the map, and the map gets smaller for them (`TGeneral.RegisterDialog`, `AoWWinMan.pas` 852). When the player moves such a window or changes its size, its alignment becomes a free one (`AoWRealm.pas` 593, `AoWMagic.pas` 561, `AOWChatWin.pas` 77) and the map keeps the small height. The close of the window does not help, because `UnregisterDialog` (868) asks for the alignment from before. The background picture stays where the window was, until a reset of the layout or the next start.

**Port.** The map gets its rows back in the frame in which the player moves the window or changes its size, unless another one of the three is still open at its place. With the switch on, the map stays small.

| layer | handling |
|---|---|
| product tests | `PanelMove799Tests` moves and resizes each of the three windows with the switch off and on. It also moves, resizes, minimizes and closes every panel of the map and of a battle on five images and compares the whole image with a redraw of it |
| oracle, scenarios, frames | emulated. The hosts start with the switch |
| persistence | the saved place of the map window is unaffected, because only a map with a free alignment has one |

## 369. A shadow darkens the pixel beside a clear bit (issue 804)

**Original.** `ShowShadow555` and `ShowShadow565` in `ImageLib.pas` darken two pixels when both bits of a pair are set, and they write that pair where they read it. When the first bit is set and the second is clear, and a later bit of the same mask word is still set, they read the first pixel, add 4 to the destination index and write the dark value there (`ShowShadow565` at `@@L6`, and the same instructions in `ShowShadow555`). The pixel of the set bit stays as it was, and the pixel two places to the right takes the dark color. A clipped row handles one bit at a time and, for a shadow, reads the pixel, adds 2 and writes (`@@L22`). That pixel lands one place to the right. The last set bit of a mask word is written where it was read (`@@L8`). `ShowBitMask16` writes a set bit and then moves. `GFXE.pas` has no shadow mask. Its pair loops write at the address from before the move.

A left cut that falls inside a mask word loads that word and adds 4 to the mask pointer (`ShowShadow565` at 5354 to 5356, and the same instructions in `ShowShadow555`). After the word, `@@L19` adds 4 again. The next word of the row is skipped, and a word of the next row is drawn on this one when the skip runs past the row. `ShowBitMask16` adds 4 when it loads the next word, so the same cut keeps every word. A cut at the top starts at that row's own words. A cut of whole words on the left starts at the first word that is still visible.

`words -= (right >> 5) + 1` measures the cut from the end of the last mask word (`ShowShadow565` in the clipped setup, and the same instructions in `ShowShadow555` and `ShowBitMask16`). A width that is not a multiple of 32 then draws a whole word across the right edge. Width 70 with 10 pixels past the edge leaves 60 pixels inside and draws 64, so four pixels outside the clip go dark. At the right end of a surface those pixels land at the left of the next row. When the part still inside the clip is shorter than one mask word and the left edge of the image sits on a word boundary, `words` becomes 0 and `left` is 0. The loop then throws `AccessViolationException`. Width 30 with 5 pixels past the edge does this, and so does width 96 with 65 pixels past the edge.

**Port.** With the switch off, `Mask` walks each visible row and each visible column of the image. It reads the bit of that row and column, and a set bit writes that one pixel from its own old value. Clear bits of a word are skipped with `BitOperations.LeadingZeroCount`. The walk has no pair branch and no separate tail. The white mask uses the same walk and writes white. With the switch on, `MaskOfOriginal` runs the original routine, so the pair, the clipped tail, the skipped word, the word across the right edge and the throw all stay.

| layer | handling |
|---|---|
| product tests | `ShadowEdge804Tests` draws every pattern of three bits, aligned and not aligned, in both formats, with guard pixels, and a clipped row and the last bit of a mask word. It also draws every right cut from 0 to 66 together with the left cuts 0, 1, 5, 31, 32, 33 and 64, for widths 30, 31, 32, 33, 64, 70 and 96, on three rows, in both formats, for the shadow and the white mask, including a clip of one column and a surface whose clip is its whole width. `ARealShadowCutShortOnTheRightDrawsTheVisiblePixels` draws through `Shadow` and `BitMask`. `BlitterTests` has the hash of the port, `440 600F8A70` and `440 314AF0BC`, and the white mask `440 5A430320`. With the switch on, the hashes stay `440 42D54B7D` and `440 235901A7` |
| oracle, scenarios, frames | emulated. The hosts start with the switch |
| persistence | unaffected |

## 370. A list of the e-mail games that was not read is not written over (issue 800)

**Original.** `TEmailGameControl.Load` reads `EmailIn\egames.pfs` only when its checksum is the one in the registry (`Diplomacy.pas` 2504). With another checksum the list stays empty and nobody hears of it. The next change of the list writes the file again (2514), so every game that the file had is lost.

**Port.** A file that is there and cannot be read, because another program holds it or the system refuses it, stays as it is. The player gets one message with the path at the start, and no write touches the file until the next start, unless the player takes it away. The same holds when the settings file was not read, because the checksum is in it.

A file that is read and refused, because it is damaged or the checksum is missing or another one, moves to `egames.pfs.rejected` at the start. An older copy with other bytes stays, and the new one takes the next free name, `egames.pfs.rejected-2` and so on. The player gets one message with the path of the copy. A missing checksum means that the file comes from another installation, and the message says so. A file of the installation itself is never replaced by a write, so it stays without a message and the list of the player begins empty.

A write makes the whole new file before it replaces the old one. When it fails, the player gets one message, and the next change of the list and the exit try it again. A later failure after a good write is a new message. The original says nothing and has cut the old file by then. There is no emulation switch, because only a file that fails comes here.

| layer | handling |
|---|---|
| product tests | `EmailTurnFolderTests` loads the list while another handle holds the file and while the folder is refused, adds a game and compares the bytes of the file. It refuses two lists in a row and finds both copies, and it refuses the write, reads the message and finds the whole old file |
| oracle, scenarios, frames | unaffected. Their runs read no list of e-mail games that fails |
| persistence | unaffected. The form of the file is the same |

## 371. Choices by kind and not by a translated word (issue 536)

**Original.** Five places decide by comparing a name with a translated word. Leadership takes the name of the unit when the owner of the ability is called "Inherent" (`Army.PAS` 812). The list of players in the scenario setup turns each name back into a kind of player (`AoWSetup.pas` 995). The production window asks whether the place does "None". The start of a map and of a game leaves out each song with the title "File not found" (`AoWHSMap.PAS` 2654).

**Port.** Each place asks for the kind: whether the owner is a unit, which behavior stands behind the line of the list, whether the place has an order or an income, and whether the file of the song opened. Both sides of each comparison were made in the running language, so a save of another language never failed here, and the four languages of the original have different words in each place. The answer differs only for a language with the same word for two of these things, or for an item or a song that carries the word as its name. There is no emulation switch, because no file of the original reaches the difference.

The sixth comparison stays. `City.ValidateMap` compares the name of a city with "Noname". The name comes from the file of the map, in the language of its author. Only the map editor of the original calls it, and the game never does. A right answer needs a new field in the map.

| layer | handling |
|---|---|
| product tests | `ComparisonByKindTests` gives every text the same translation and asks each of the five places |
| oracle, scenarios, frames | unaffected |
| persistence | unaffected |

## 372. Texts that the original does not look up (issue 536)

**Original.** The progress of a file in a network game, the heading "Damage Types:" of an ability and seven lines of the credits are English in every language. They are in quotes in the code without a lookup.

**Port.** They have the language of the game, like the texts of section 361. So do the sentences for a file that the game cannot read or write, and the screen of a phone that asks for the game files. That screen comes before the settings exist, so it takes the language of the device. An English game shows what it showed before.

The sentence for a file in English names the exact rule that the file breaks. Another language has one sentence for each of nine groups of errors and four more for a failure of the system, of the program and of the game files. The place in the file and the value stand behind it. The log always has the code and the English sentence. `texts.md` section 12 names what stays English. No rule of the game reads these texts, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `DrawnTextTests` marks the answer of each lookup, opens the windows, plays days and a battle, and fails for a text without a mark. `PlainTextSourceTests` fails for a text in quotes that goes straight to a control or a message. `FileErrorTextTests` checks the sentences for files and the screen of the phone. `TextCatalogTests` asks for the four translations of each text |
| oracle, scenarios, frames | unaffected in English |
| persistence | unaffected |

## 373. A phone names no folder that its player cannot open (issue 809)

**Original.** A message about a file names the file with its full path.

**Port.** A desktop does the same, with the path of the computer. On an iPhone and an iPad the player sees one folder in the Files app, and a full path there names nothing that the player can find. So a message names a file as that app shows it, from the folder of the game on: `Save/north.oasg`, `EmailIn/egames.pfs`. A file in a closed folder has its file name alone. A relative path keeps the folders it names, such as `Save/north.oasg`. A sentence that is about the place itself has a second form without a place, for example for the settings file. That form names the folder of the game and does not name the Files app, so the same words are true on an iPhone and on Android.

The message of a system error has the full path in it. A phone shows the kind of the error in its place: no free space, no right, no such file, or no reading and no writing. An error of the program keeps its message. The full path of the player folder goes from it, and the name from that folder on stays. A closed folder leaves the file name alone. A full path that matches no known folder also leaves the file name. That path starts at the beginning of the text or after a space, a quote or a bracket. It is `/name/name` with at least two separators, or a drive letter with `:\`. It ends at a quote, a space, or the punctuation that ends the sentence. TCP/IP, a date, a fraction, km/h, and/or and an address such as https stay.

`PlayerFiles` holds this rule, and `FileErrorText` holds it for the sentences of a file that was not read or written. `Aow.Formats` gives the code, the values and the English sentence, and knows neither the phone nor the language. The log gets what a message leaves out. A start that fails before the log is open writes it to the error stream, which is the log of the system.

Android shows full paths. Its folder is `Android/data/org.int19h.openaow/files` on the shared storage, and a computer reaches it over USB. A device without shared storage has the closed storage of the application in its place, and then Android follows the rule of the iPhone.

| layer | handling |
|---|---|
| product tests | `PlayerPathMessageTests` compares every kind of message on a desktop and on a phone, and gives it reasons with a slash that is no path. `FileErrorTextTests` checks the German sentences of a phone |
| oracle, scenarios, frames | unaffected, they run as a desktop |
| persistence | unaffected |

## 374. Whole sentences in place of joined words (issue 536)

**Original.** The code joins two translated texts with a blank in the order of English: "Elves" and "begin their round.", "Fire" and "Damage", "Orc" and "Hero", "Gold Rush" and "Enchantment". German, French, Italian and Spanish then show words in a wrong order or form, such as "Feuer Schaden" and "Elfen haben Runde beendet". The code chooses between two texts for 1 and for every other number, and other languages have more forms. Some translations of a message lost their value, such as "Nächster Spieler" for "Next Player: %s".

**Port.** Each of these sentences is one text with its values, and a text with a number has a form for each kind of number of the language (`texts.md` section 2). The four languages have translations of the port for the sentences that were joined, for the texts with "(s)" and some others with a number, and for eight messages with a lost value. The duration of a global enchantment and the turn limit in the setup keep the capital letters of the language. An English game shows what it showed before, so there is no emulation switch. Two more messages with a lost value, "%s Spells" and "Leader of the %s", have no place in the code of the port.

A message that goes into the logbook or a save is a finished sentence as before, and nothing translates it again. The line of an exploration site with the result of its battle is one of them, and the code still joins it.

| layer | handling |
|---|---|
| product tests | `PluralTextTests` checks the rules, a language with three forms in the running game, the sentences in the five languages, and their width |
| oracle, scenarios, frames | unaffected in English |
| persistence | unaffected |

## 375. Capitals, a first start, and the production queue (issue 536)

**Original.** The code folds a translated word to small letters, so a German noun loses the capital its translator wrote. A settings value for the language is read and then forced to English. The production queue of the city screen and of the production screen carries the tooltip "Lists unit's abilities", the sentence of the ability list (`data/forms/AoW/CityScreen.txt` and `ProductionScreen.txt`, control `QueueLB`).

**Port.** English still folds those words, so an English game matches the original. Another language keeps the case of its translation. A start with no saved language, including a settings file that was damaged and not adopted, uses one answer for the import screen, for the texts shown before the settings are read, and for the game. That answer is the language of the device, or a folder of that language in the installed game, and otherwise English. A locale of POSIX becomes a tag before the comparison, so `pt_BR.UTF-8` is `pt-BR`. The stored name of the folder is the tag, and a different capital is another folder. Before the game files are installed there is no `Text` folder, so the answer there can differ only for a language that the port does not ship. The message about the damaged file stays. A saved number keeps its old meaning, and 0 stays English. OK in the language row saves the language the row shows when no language is saved yet, also when the player left the row as it was. Cancel saves nothing. The queue says what it shows, in the five languages. The ability list and the lists in the leader setup keep the text of the original. An empty English cell of the dictionary is the source, so a repair written for one control does not replace the same sentence on another control. Each dictionary place keeps one entry. The repair of the queue is its own entry, and it names both places of the queue. A plural row keeps the entry of the port, because that row is another text. An English game shows the new queue sentence, so this one text differs from the original.

| layer | handling |
|---|---|
| product tests | `ShownCaseSourceTests` keeps the fold in English and the written case in the other languages, and it reads the game, the platform and the two phone hosts one line at a time. `FirstStartLanguageTests` starts a missing file and a damaged file in the device language, a language folder of the install, a POSIX locale, and a folder whose capitals differ, and it saves the shown language on OK when nothing is saved. `ProductionQueueTextTests` reads the queue sentence in the five languages, keeps the ability list on the dictionary text, keeps one export entry for the queue repair, and keeps a port entry when the only row at that place is plural |
| oracle, scenarios, frames | unaffected in English, apart from the queue tooltip, which those layers do not picture |

## 376. Video settings use a scale and a mode, and mobile windows share one minimum (issues 815 and 816)

**Original.** The video dialog lists the desktop window and DirectDraw modes. Allow Resolution Switches chooses between the title's original 640 by 480 rule and the selected display size. The port formerly fixed scale at startup, used 734 by 372 as the minimum on iOS and 720 by 360 on Android, and stored display width and height.

**Port.** The dialog lists whole scales with effective picture sizes and has full-screen and Large Title Screen boxes. Scale and mode persist beside the new title setting, whose missing key falls back to the old switch. Legacy width and height migrate to the nearest scale. The host fits scale to each new output and restores the preference when space returns. Full-screen pictures, titles and explicit scenes use real window output rather than the desktop panel. Back surfaces, open windows and panels, pointer, touch, pen, cursor, keyboard and edge scrolling follow the fitted scale. One output event resets the layout once and preserves panel places. Desktop keeps its 640 by 480 minimum. Phones and tablets share 640 by 320. A phone hides both boxes and reclaims their layout rows. An iPad shows the system mode read-only through `ISystemWindow` and hides the title box. Its desired minimum reaches the system before output fitting, so a small floating window can grow after a scale choice. Opening the dialog resets every control to the state in use. Each control then follows live state until the player picks a value. A scale pick stays while its row remains, and a removed row is forgotten before the selection follows live state again. Apply clears the picks and records only real changes. Large Title Screen waits for Apply and is discarded when the dialog closes without it. A scale change requires the player's picked row, and mode and title changes require their picked boxes. Command-line choices last for one run, while applying the dialog stores the choices. Phones and tablets ignore legacy size migration and keep the scale passed by the app, while a stored `Video/Scale` from the player applies on every device. A default scale, mode or title is not stored as a player choice. Stored choices and migrated old choices persist.

`Workspace/Main Window Position` stores ordinary output width and height without the frame, written on exit and when the player enters full screen. A dragged size returns on the next start and after full screen in the same run. Startup clamps it to the minimum image and usable desktop, and legacy width and height apply only when no stored size exists. Full-screen, maximized, minimized, command-line and mobile sizes are not stored. `Main Window State` restores maximized state and never stores or restores minimized state. A minimized close stores the state reported after restoration, and full screen keeps the state of the window before it. A stored Minimized starts as an ordinary window. A damaged position with a missing number, text outside the integer range or an overflowing difference gives no stored size and never stops startup.

The changed form declares the new label, box tooltip and handler. The checked frame manifests have no fixture that opens the old video dialog, so no expected frame needs a changed-image declaration. `FormListPicture780Tests.VideoDialogFitsEveryLanguageAtDesktopAndPhoneSizes` draws the new dialog at 640 by 480 and at the phone size in all five languages. `AOW_LAYOUT_PICTURES` writes those pictures for review.

| layer | handling |
|---|---|
| product tests | `VideoSettingsTests` checks scale lists, migration, the shared minimum and resize fitting on the named desktop, tablet and phone outputs. `TitleSceneSizeTests` checks the running dialog, title rule, real full-screen output, phone layout and read-only tablet. `VideoResizeTests` checks one layout per output event and panel places over 30 resizes. `SmallWindowSurveyTests` surveys upright layouts and opens and closes the named real-content dialogs. `DesktopWindowTests`, `WindowedFlagTests` and `SidePanelStackTests` exercise real mode switches and panel preservation. `FormListPicture780Tests.VideoDialogFitsEveryLanguageAtDesktopAndPhoneSizes` draws and checks the pictures |
| forms | changed form declaration: Scaling, Full Screen, Large Title Screen, its tooltip and handler |
| frames | unaffected. No checked manifest fixture opens the video dialog |
| oracle, scenarios | unaffected. Those runs do not open the video dialog |
| persistence | unaffected in game saves. Video settings migrate as section 79 says |

## 377. The wheel and two fingers on a trackpad move the map, turn pages and magnify (issue 814)

**Original.** It knows no wheel. The map moves when the pointer is at the edge of the screen, with the arrow keys and with the small map.

**Port.** Two fingers on a trackpad move the world map and the map of a battle in both directions, as two fingers on a touch screen do. The wheel of a mouse moves them up and down, and sideways with Shift or with a tilted wheel. The place where the gesture starts decides: over a list, a text or a page the wheel scrolls that, over the small map it does nothing, and under a dialog the map stands still. During a drag with a button the map stands still too. A scroll or a swipe of a finger to the side turns one page of the spell book or of the briefing of a campaign. A pinch on a trackpad magnifies the picture about the pointer, as two fingers on the glass do. Lists and pages scroll in the direction that the player set in the system. `platform.md` section 3 has the distances and the end of a gesture. No rule of the game reads the wheel, so there is no emulation switch.

| layer | handling |
|---|---|
| product tests | `WheelScrollTests` checks the gesture and the unit of each system. `WheelMapTests` turns the wheel over the world map, a battle, a list, a dialog and the small map. `BookSwipeTests` and `TouchGesturesTests` turn the pages. `ScreenViewTests` and `TrackpadPinchTests` magnify. `DesktopWindowTests` sends the events of SDL |
| oracle, scenarios, frames | unaffected, they have no wheel |
| persistence | unaffected |

## 378. A start on a desktop finds the game files or asks for them (issue 821)

**Original.** The program starts from its own folder, so its files are always there. Its setup writes the folder into the registry.

**Port.** A start without `--game-root` and without `AOW_GAME_ROOT` uses the folder that the player chose before, then the files that the port unpacked before, then an installed copy that GOG, Steam or the original game names. Without any of them a screen asks for the folder of an installed game, for the installer of GOG or for a zip file. `--choose-game` shows it again. `platform.md` section 7.1 has the order, the places and the rules. Before, such a start ended with an error that names `--game-root`. A system without a display still gets that error.

The texts of the screen that are new have translations of the port that no native speaker checked.

| layer | handling |
|---|---|
| product tests | `DesktopGameFilesTests` removes one place after the other, and it has stand-ins for the registry and for Steam. `DesktopImportScreenTests` presses the buttons with stand-ins for the dialogs, and it measures every sentence in five languages. `DesktopImportWindowTests` has the window of SDL. `StartNoticeTests` has the rule for the boxes of a start (`platform.md` section 7.2) and the early ends |
| oracle, scenarios, frames | unaffected, they name the game folder |
| persistence | unaffected, `General/Game Folder` is a new value in the settings |

## 380. A new size of the image keeps the map, the windows and the lists (issue 824)

**Original.** The player changes the size of the image only in the video dialog. `TGeneral.ResetLayout` (`AoWWinMan.pas` 231) closes the hero, the realm, the magic, the party and the chat window then. The first pixel of the map stays the first pixel, so the middle moves by half of the change. A list keeps its first row, and a list at its end shows older rows when it gets lower. The small map draws itself again in steps, one in each update of its window, and a window below a dialog gets no update.

**Port.** A tablet turns and a window changes at its corner, so a new size is no new start. `General.FollowImage` gives the windows their places for the image and closes none. Nothing in the closed windows depended on the size, except their place and the rows that the map leaves free for them. Reset Layout in the menu still closes them. `HexSpriteMapViewer.ResizeScene` keeps the middle of the map and the selected army or unit. `ScrollAnchor` keeps the place of each list and each text. The small map draws itself whole at once. `graphics.md` section 7.4 has the rules.

Every rule keeps the choice of the player and computes each size from it. A way back to the first size gives the first picture, and a row of small steps adds no rounding.

The page of a chosen faction has a picture with only the half that changes (`FactionS.ILB` cells 1 and 2). The original draws it over the picture of the choice, which is on the panel before it. A new size of the image leaves nothing of that, and the page kept only its half. The port draws both when it draws the whole panel (`FactionSelectionWindow.DrawWholePicture`).

A tool tip closes, and so does a menu that opened at the pointer, because something else is at that place now. A press of a finger that is still on the glass ends without a click. A tap whose finger lifted just before the change gets its release at once, on the point of the old image where it was pressed. The place of the last touch is forgotten, because it can be at the edge now, where a pointer scrolls the map. A window that the player made smaller than the free place, the map window, gets the free place again, as in the original.

An event that waited in the queue during the change is computed with the window that it came from. Without that, a finger that stood still while an iPad mini turned moved the map of a battle by 287 and 522 pixels, because its place is a fraction of the window and the window had its new size already (`graphics.md` 7.4).

| layer | handling |
|---|---|
| product tests | `SizeChange824Tests` checks the map and the battle on the way through seven sizes and back, a pulled corner, and rows of random sizes with fixed seeds. `SizeChangeWindows824Tests` compares each open window with a window that opens at the new size, and the small map with a whole new one. `SizeChangeLists824Tests` has the lists and the texts. `SizeChangePages824Tests` compares each page of a campaign and each window of a game after the change with the same page that opens at the new size, with its picture. `ScreenViewTests` and `PenInputTests` have the magnifier and the finger. `SizeChangeQueue824Tests` gives a hidden window its new size while events of a finger, a pinch, a mouse, a wheel and a pen wait |
| oracle, scenarios, frames | emulated. The hosts start with `AOW_EMULATE_ORIGINAL_BUGS=1`, and the switch gives the original behavior of this section |
| persistence | unaffected |

## 381. The load window and the save window delete a save (issue 798)

**Original.** The file dialog has Open and Cancel. It has no button that deletes a save.

**Port.** Load and Save show Delete beside Cancel, with the same look as those buttons. The button is off when nothing is selected, when the selected file belongs to the installed game, and when the window shows maps. The text of a button that is off is dark brown, so it can be read on the gold face, and it is weaker than black. The knot between Cancel and Delete is the same ornament as the knot between Open and Cancel. It asks one question that names the save. The dialog keeps that question, and the key handler leaves the message window when the question is answered. No is the default. Enter gives No. Escape dismisses the question and that is No as well. A later question on the same window keeps the keys it already had. Enter and Escape do not answer it. The question is modal to the file window. The overlay rises to the priority of the message window, so a click does not reach Cancel, Open, the rows or the sort buttons. Closing the file window answers No. A second Delete while the question is pending or shown does nothing. A question that is dropped without an answer ends that state. When the pending value is still the cover the question raised, the question puts the earlier value back. When the pending value is something else, somebody else has the overlay and the question changes neither value. A new size of the image, while the question is shown, keeps that cover. The file window and the question then stand where they stand when they open at that size. The file window, with Delete, is one of the windows that `SizeChangePages824Tests` opens at each size. It is not a window beside the map, so `SizeChangeWindows824Tests` does not place it with those. The Delete key asks when the name field does not have the focus. In the name field the key edits the text. `PlayerSaves` is the one rule. It asks `IFileSystem.SaveFolder` for the folder. It deletes the player's file and the companion that ends with `.seat.json`. An installed file of the same name stays in the list and the button turns off for it. A link out of the player's folder is refused. A refused delete shows `PlayerFiles.Reason` and the file stays. The list is read again after every attempt, including a refused one. Once the save is gone, the delete has succeeded. A companion that stays is a line in the log and the player sees no error. A later save of the same name does not take that companion, because the companion holds the hash of its own save. A file that is already gone is not an error and the list is read again. The next save is selected and the list stays at its place. After the last row, the load window clears the name. In the save window a name the player typed stays, and a name that came from the row goes. The autosave can be deleted and the next autosave is written as usual. The save the game was loaded from can be deleted and the running game goes on. A remembered file name survives a file that is gone.

| layer | handling |
|---|---|
| product tests | `FileDialogDeleteTests` checks the button, the question, the keys, a later question on the same window, the companion, a companion that stays, a click beside the question, a question that waits behind a notice, a file window that closes onto No, the name after the last save, the installed file, a refused delete, a missing file, the overlay the question raised, and a cover that arrives while the question is up. `SizeChangeWindows824Tests` checks that cover and the place after a new size. `SizeChangePages824Tests` counts the file window among the windows it opens. `FileDialogDeleteLayoutTests` draws the window at each size and in the five languages, and draws a selected player save, the question and the list after the delete |
| forms | changed form declaration for the wider window, the knot between Cancel and Delete, the pinned buttons and Delete |
| frames | unaffected |
| oracle, scenarios | unaffected |
| persistence | a deleted save is gone. The last file name stays the name of that file |

## 382. macOS and iPadOS show the commands of the game in their menu bar (issue 819)

**Original.** It has no menu bar. Its dialogs list the saves of its own folder.

**Port.** The menu bar has File, Edit, View and Help with the commands Open, Save, Paste, the scales of the video settings, Full Screen and the texts of the help. Each one does what its twin in the game does and is possible where the twin is. Open and Save use the dialogs of the system, so a save can lie in any folder. Open takes maps too (section 383). The game writes by itself only in its own folder: the name of an opened file outside counts as no name for the exit and for a turn of an e-mail game, and both ask for one. `platform.md` section 3.1 has the table and the rules. The other systems have no menu.

Save... writes the file into `Outgoing` in the user folder, and the system takes it from there. The game counts as saved only when the player has the file, and only when the game did not change after the write. Each other save of the game clears the mark at the write, as in the original.

The Load dialog proposes the last name only when the file lies in the folder that it shows, and the Save dialog proposes the name without the folder. Before, a save from outside on macOS or Linux put its path into the field.

The switch to full screen of macOS ends after the call returns. The picture kept the size of the window then, with Alt+Enter too. It now gets the size of the screen when the switch is done.

The names of File, Edit and View and of the three commands have translations of the port in the words of macOS. Help has the title of the help window, and Full Screen has the text of the video settings. No native speaker checked them.

| layer | handling |
|---|---|
| product tests | `GameCommandsTests` reads and picks the commands in the running game without a menu bar: what is possible in each place, the twin of each command, files outside, a save that the player cancels, five languages and the keys. `PbemSaveDialogTests` has the e-mail game |
| oracle, scenarios, frames | unaffected, they have no menu |
| persistence | unaffected. `Outgoing` holds a file while the dialog of the system is open. After a crash or an end with an open dialog the finished file stays there until the next start, which empties the folder |

## 383. Saves and maps open from outside of the game (issue 820)

**Original.** A save as the start argument opens behind the title. Every other argument is ignored, also a save that is gone. A map starts only from the list of the game, and its name starts at the folder of the game.

**Port.** A save or a map opens from a start argument, a drop on the window, the file manager of macOS, iPadOS, iOS and Linux, and Open... `platform.md` section 3.2 has the ways and the rules. A map opens the page that starts a scenario, with the map chosen for a game of one player. The map can lie in any folder. `SetupSettings.MapName` has its whole path then.

A file that does not open gives a message with its name. This includes a start argument that is no option, so a start with a wrong file is not silent.

| layer | handling |
|---|---|
| product tests | `OpenFileTests` opens each kind at the title, on the page and in the running game, refuses each wrong file there, and starts a game from a map of another folder. `DesktopWindowTests`, `DesktopImportWindowTests` and `TitleSceneSizeTests` have the drop, the screen for the game files and the start argument. `WindowIconTests` has the types of the systems |
| oracle, scenarios, frames | unaffected, they open no file from outside |
| persistence | unaffected. A save stores the title of its map and not the path of the map file |

## 384. The Save dialog proposes the name of the game that runs (issue 819)

**Original.** The Load dialog stores the picked name right after the click (`AoWFileDialog.pas` 376), before the question about the game that is not saved. After Cancel, or when the file does not load, the Save dialog proposes the name of the file that did not open. A player who accepts it writes the running game over the save of another game. A new scenario or a new campaign proposes the name of the game before it in the same way.

**Port.** The name and the folder of the dialog change when a game has started (`FileDialogWindow.TakeNameOfGame`, which `General.StartGame` calls for each start), and not at the pick. Cancel, a refused file and a load that fails leave both as they are. This is a clear mistake of the original, so the fix has no switch.

| layer | handling |
|---|---|
| product tests | `OpenFileTests.APickThatOpensNothingLeavesTheNameOfTheGame` has each end of a pick, in the dialog of the game and from outside. `AGameThatStartsGivesItsNameToTheSaveDialog` has the starts. `Issue715LoadAfterSaveTests` has the load after the save of the running game |
| oracle, scenarios, frames | unaffected, no comparison cancels a load and saves after it |
| persistence | unaffected |
