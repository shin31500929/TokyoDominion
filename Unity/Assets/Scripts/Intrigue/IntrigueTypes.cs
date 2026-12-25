using TokyoDominion.Roulette;

namespace TokyoDominion.Intrigue
{
    public enum IntrigueKind
    {
        /// <summary>離間工作: ends the target's alliance with its strongest ally.</summary>
        Estrange,

        /// <summary>寝返り工作: a part of the target's troops changes sides.</summary>
        Defection,

        /// <summary>かく乱工作: weakens the target's defence for a short time.</summary>
        Disrupt,
    }

    /// <summary>What an intrigue that was carried out led to.</summary>
    public sealed class IntrigueResult
    {
        internal IntrigueResult(IntrigueKind kind, RouletteRoll roll)
        {
            Kind = kind;
            Roll = roll;
        }

        public IntrigueKind Kind { get; }
        public RouletteRoll Roll { get; }

        /// <summary>The ally that the target lost, or null.</summary>
        public string LostAllyId { get; internal set; }

        /// <summary>Troops that joined the plotter.</summary>
        public int Defectors { get; internal set; }

        /// <summary>Trust (信用) lost because the plot came to light.</summary>
        public float TrustLoss { get; internal set; }
    }
}
