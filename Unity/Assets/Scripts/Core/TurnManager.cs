using System;

namespace TokyoDominion.Core
{
    public sealed class TurnManager
    {
        public int CurrentTurn { get; private set; } = 1;
        public event Action<int> TurnAdvanced;

        public bool AdvanceTurn()
        {
            if (CurrentTurn == int.MaxValue)
            {
                return false;
            }

            CurrentTurn++;
            TurnAdvanced?.Invoke(CurrentTurn);
            return true;
        }
    }
}
