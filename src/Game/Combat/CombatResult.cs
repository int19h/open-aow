// Translated from AoWE.pas.

namespace Aow.Game.Combat;

public enum CombatResult : byte
{
    Idle = 0,
    Busy = 1,
    CannotInflictDamage = 2,
    Victory = 3,
    Defeat = 4,
    BothDefeated = 5,
    NoDefenders = 6,
    Undecided = 7,
    CannotBreachWall = 8,
    Fled = 9
}

/// <summary>What the result of a battle, or of a prediction, means for the two sides.</summary>
internal static class CombatResultSides
{
    extension(CombatResult result)
    {
        /// <summary>The attacker takes the place: he beat the defenders, or it had none.</summary>
        public bool IsWonByAttacker => result is CombatResult.Victory or CombatResult.NoDefenders;

        /// <summary>One side holds the place at the end. A battle that kills both sides, or that stops, has no winner.</summary>
        public bool HasWinner => result.IsWonByAttacker || result == CombatResult.Defeat;

        /// <summary>
        /// The attack does not get through: the attacker lost, or he cannot hurt the defenders, or a wall stops him.
        /// The computer then grades the attack by the loss of the defenders, and the group is too weak for the target.
        /// False for BothDefeated and Undecided, because the defenders did not throw the attacker back. A prediction
        /// gives neither of the two.
        /// </summary>
        public bool IsRepelled => result is CombatResult.CannotInflictDamage or CombatResult.Defeat or CombatResult.CannotBreachWall;
    }
}
