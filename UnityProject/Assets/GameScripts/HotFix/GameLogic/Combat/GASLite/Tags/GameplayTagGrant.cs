namespace GameLogic.Combat.GAS
{
    internal sealed class GameplayTagGrant
    {
        internal GameplayTagGrant(long tagId)
        {
            TagId = tagId;
        }

        internal long TagId { get; }
    }
}
