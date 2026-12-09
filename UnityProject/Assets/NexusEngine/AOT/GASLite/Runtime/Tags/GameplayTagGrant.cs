namespace GameLogic.Combat.GAS
{
    internal sealed class GameplayTagGrant
    {
        internal GameplayTagGrant(GameplayTag tag)
        {
            Tag = tag;
        }

        internal GameplayTag Tag { get; }
    }
}
