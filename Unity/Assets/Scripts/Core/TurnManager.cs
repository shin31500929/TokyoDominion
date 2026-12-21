using System;

namespace TokyoDominion.Core
{
    public sealed class TurnManager
    {
        public TurnManager(int startTurn = 1)
        {
            CurrentTurn = Math.Max(1, startTurn);
        }

        public int CurrentTurn { get; private set; }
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
