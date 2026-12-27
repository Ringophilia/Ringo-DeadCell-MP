namespace RingoMP.Net
{
    public enum DownState : byte
    {
        Standing,
        Rescuable,
        WaitingForNextLevel,
    }

    /// Holding interact belongs to one nearby player. Losing the target or
    /// releasing the button can never transfer partial progress to another hero.
    internal sealed class RescueHold
    {
        public const double Seconds = 1.5;
        public int? Target { get; private set; }
        double elapsed;
        public double Fraction => elapsed / Seconds;

        public bool Advance(int? target, bool holding, double dt)
        {
            if (!holding || Target != target)
            {
                elapsed = 0;
            }
            Target = target;
            if (!holding || target == null || elapsed >= Seconds)
            {
                return false;
            }
            elapsed = System.Math.Min(Seconds, elapsed + dt);
            return elapsed >= Seconds;
        }

        public void Reset() => Advance(null, false, 0);
    }
}
