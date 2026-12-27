using dc.pr;

namespace RingoMP.Net
{
    /// Short co-op events use the same HUD line as the longer actions. Retain
    /// only the latest event so a stale reconnect or rescue prompt cannot queue up.
    public static class Notice
    {
        const double Seconds = 3;
        static Level? level;
        static Phrase phrase;
        static double left;

        public static void Say(Phrase message)
        {
            if (Game.Class.ME?.hero is { destroyed: false, _level: { destroyed: false } here })
            {
                level = here;
                phrase = message;
                left = Seconds;
            }
        }

        public static Phrase? Update(double dt)
        {
            if (level != null && (left -= dt) > 0 && ReferenceEquals(level, Game.Class.ME?.curLevel))
            {
                return phrase;
            }
            level = null;
            return null;
        }
    }
}
