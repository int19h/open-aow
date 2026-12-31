// Translated from AoWE.pas.
using Aow.Engine.Nodes;

using Aow.Game.Magic.Abilities;

using Aow.Game.Magic.Spells;

using Aow.Game.Session;

using Aow.Game.Units;

namespace Aow.Game.AI;

public class CastSpellAIPlayerAction : AIPlayerAction, IAIPlayerActionClass
{
    private const int MaximumCastingTurns = 8;
    private const int ManaPerCastingHero = 250;

    // Spells.PAS:1543
    // state, casting heroes, idle heroes, pending heroes, candidate actions
    public CastSpellAIPlayerAction(CustomNode? owner) : base(owner)
    {
        _castingHeroes = [];
        _idleHeroes = [];
        _pendingHeroes = [];
        _castSpellActions = new AICastSpellActionList(null) { Holder = CreationHolder() };
    }

    private Step _step;

    private bool IsDone { get; set; }

    private readonly List<Hero> _castingHeroes;
    private readonly List<Hero> _idleHeroes;
    private readonly List<Hero> _pendingHeroes;
    private readonly AICastSpellActionList _castSpellActions;

    // Spells.PAS:1561
    public override bool Activate()
    {
        bool result = base.Activate();
        Player player = Control.Player;
        if (player.PlayerIndex != PlayerId.Independent)
        {
            Enter(Step.CollectCastingHeroes);
            for (int i = 0, last = player.Heroes.Count - 1; i <= last; i++)
            {
                Hero hero = player.Heroes[i];
                if (hero.GetAbilityEnabled(AbilityId.SpellCasting) && hero.Owner is not null)
                {
                    (hero.CastingSpellId is null ? _idleHeroes : _castingHeroes).Add(hero);
                }
            }
        }

        return result;
    }

    // Spells.PAS:1678
    public override bool Process()
    {
        Player player = Control.Player;
        if (player.PlayerIndex != PlayerId.Independent)
        {
            while (!IsDone && Engine.StrategicMap.AIExecutor.ProcessTimeLeft > 0 && !player.IsBusy)
            {
                ProcessStates();
            }

            return !IsDone;
        }
        else
        {
            return false;
        }
    }

    // Spells.PAS:1581
    public void PrefetchCastSpellActions(Hero hero)
    {
        SpellList spells = new();
        Control.Player.MagicControl.ListSpells(spells, spellTypes: SpellTypes.Unit | SpellTypes.Global);
        for (int i = 0, last = spells.Count - 1; i <= last; i++)
        {
            // The magic control lists only spells.
            if (hero.CastingTurns(spells[i]!) < MaximumCastingTurns)
            {
                spells[i]!.AIPrefetchCastSpellActions(hero, actions: _castSpellActions);
            }
        }
    }

    // Spells.PAS:1593
    public int CastingHeroesMax()
    {
        Player player = Control.Player;
        return (player.MagicControl.Mana / ManaPerCastingHero) + 1;
    }

    // Spells.PAS:1600
    public void ProcessStates()
    {
        Hero? hero;
        bool done;
        switch (_step)
        {
            case Step.CollectCastingHeroes:
                if (_castingHeroes.Count != 0)
                {
                    _pendingHeroes.Clear();
                    _pendingHeroes.AddRange(_castingHeroes);
                    Enter(Step.FinishCastingHeroes);
                }
                else
                {
                    Enter(Step.OfferNewCasts);
                }

                break;
            case Step.FinishCastingHeroes:
                if (_pendingHeroes.Count != 0)
                {
                    done = false;
                    hero = _pendingHeroes[0];
                    if (hero.IsInUnitControl && hero.Owner is not null && !hero.UnitStatus.Contains(UnitStatuses.Killed))
                    {
                        if (hero.CastingSpellId is not null)
                        {
                            done = Engine.GamePack.SpellControl[SpellId.FromInt32(SpellIdExtensions.ToOriginal(hero.CastingSpellId))].AIExecuteCastSpellAction(hero);
                        }

                        if (!done)
                        {
                            _idleHeroes.Add(hero);
                            _ = _castingHeroes.Remove(hero);
                            _ = hero.ExecuteCancelCasting();
                        }
                    }

                    _pendingHeroes.RemoveAt(0);
                }
                else
                {
                    Enter(Step.OfferNewCasts);
                }

                break;
            case Step.OfferNewCasts:
                int castingHeroesMax = CastingHeroesMax();
                if (_castingHeroes.Count < castingHeroesMax && _idleHeroes.Count != 0)
                {
                    _pendingHeroes.Clear();
                    _pendingHeroes.AddRange(_idleHeroes);
                    _castSpellActions.Clear();
                    Enter(Step.PrefetchIdleHeroes);
                }
                else
                {
                    MarkDone();
                }

                break;
            case Step.PrefetchIdleHeroes:
                if (_pendingHeroes.Count != 0)
                {
                    hero = _pendingHeroes[0];
                    if (hero.IsInUnitControl && !hero.UnitStatus.Contains(UnitStatuses.Killed))
                    {
                        PrefetchCastSpellActions(hero);
                    }

                    _pendingHeroes.RemoveAt(0);
                }
                else
                {
                    Enter(Step.CastBestSpell);
                }

                break;
            case Step.CastBestSpell:
                if (_castSpellActions.Count != 0)
                {
                    _castSpellActions.SortOnPriority();
                    done = false;
                    while (!done && _castSpellActions.Count != 0)
                    {
                        int candidateCount = 0;
                        while (true)
                        {
                            bool isNearBest = candidateCount < _castSpellActions.Count;
                            if (isNearBest)
                            {
                                AICastSpellAction action = _castSpellActions[candidateCount];
                                AICastSpellAction bestAction = _castSpellActions[0];
                                isNearBest = action.Priority >= bestAction.Priority * AIPriorities.BestActionPriorityFactor;
                            }

                            if (!isNearBest)
                            {
                                break;
                            }

                            candidateCount += 1;
                        }

                        int index = Engine.StrategicMap.Random(candidateCount);
                        AICastSpellAction chosenAction = _castSpellActions[index];
                        hero = chosenAction.Source as Hero;
                        if (hero is { IsInUnitControl: true } && !hero.UnitStatus.Contains(UnitStatuses.Killed))
                        {
                            AICastSpellAction action = _castSpellActions[index];
                            if (Engine.GamePack.SpellControl[action.SpellId].AIExecuteCastSpellAction(hero))
                            {
                                _castingHeroes.Add(hero);
                                _ = _idleHeroes.Remove(hero);
                                done = true;
                            }
                        }

                        _castSpellActions[index].Dispose();
                    }

                    if (done)
                    {
                        Enter(Step.OfferNewCasts);
                    }
                    else
                    {
                        MarkDone();
                    }
                }
                else
                {
                    MarkDone();
                }

                break;
            default:
                break;
        }
    }

    // Spells.PAS:1559
    public static new int Priority => 23;

    private void Enter(Step step)
    {
        _step = step;
        IsDone = false;
    }

    private void MarkDone() => IsDone = true;

    private enum Step
    {
        CollectCastingHeroes,
        FinishCastingHeroes,
        OfferNewCasts,
        PrefetchIdleHeroes,
        CastBestSpell,
    }
}
