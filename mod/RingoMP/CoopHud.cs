using dc;
using dc.h2d;
using dc.pr;
using ModCore.Utilities;
using RingoMP.Net;

namespace RingoMP
{
    /// A compact status line for actions that outlast a speech bubble. It belongs
    /// to the current game's HUD and disappears when no action is in progress.
    internal sealed class CoopHud
    {
        const int Cyan = 0x63E2FF;
        const int Amber = 0xFFCD73;
        const int Mint = 0x7DF3BE;
        const int Muted = 0xC2D9F3;
        const int Coral = 0xFFA290;
        const int Background = 0x071427;
        const int Track = 0x334663;
        const int MaxName = 14;

        readonly record struct Status(Phrase Label, int Color, int First = 0, int Second = 0, string? Name = null)
        {
            public string Caption => Label switch
            {
                Phrase.RescueTime => Translations.Get(Label, First),
                Phrase.RescueHold => Translations.Get(Label, Translations.Drawable(Name ?? $"P{First + 1}", MaxName)),
                Phrase.DoorCount => Translations.Get(Label, First, Second),
                _ => Translations.Get(Label),
            };
        }

        Graphics? panel;
        Graphics? fill;
        Status? shown;
        int width;
        int height;

        public void Update(NetSession net, double dt)
        {
            var notice = Notice.Update(dt);
            var status = Current(net, out var progress);
            if (status == null && notice is { } message && !net.Life.Wiped)
            {
                status = new Status(message, message == Phrase.PartnerDown ? Amber : Muted);
            }
            if (status == null || Game.Class.ME is not { hero.destroyed: false, hud: { destroyed: false, root: { } root } } game ||
                game.curLevel is not { destroyed: false } || game.hasCinematic())
            {
                Clear();
                return;
            }
            var scene = Boot.Class.ME.s2d;
            if (shown != status || panel == null || !ReferenceEquals(panel.parent, root) || width != scene.width || height != scene.height)
            {
                Clear();
                shown = status;
                width = scene.width;
                height = scene.height;
                Draw(root, status.Value, progress != null);
            }
            if (fill != null)
            {
                var fraction = System.Math.Clamp(progress ?? 0, 0, 1);
                if (fill.scaleX != fraction)
                {
                    fill.scaleX = fraction;
                    // The proxy writes the field directly, so invalidate Heaps' cached matrix.
                    fill.posChanged = true;
                }
            }
        }

        static Status? Current(NetSession net, out double? progress)
        {
            progress = null;
            var life = net.Life;
            if (life.Wiped)
            {
                return null;
            }
            if (!net.Connected && net.LinkDown)
            {
                return new(Phrase.StateReconnecting, Amber);
            }
            if (life.Local == DownState.Rescuable)
            {
                progress = life.RescueRemaining;
                return new(Phrase.RescueTime, life.SecondsLeft <= 5 ? Coral : Amber, life.SecondsLeft);
            }
            if (life.Local == DownState.WaitingForNextLevel)
            {
                return new(Phrase.RescueTooLate, Muted);
            }
            if (life.RescueTarget is { } slot)
            {
                progress = life.RescueProgress;
                return new(Phrase.RescueHold, Mint, slot, Name: net.Look.NameOf(slot));
            }
            if (net.LinkDown)
            {
                return new(Phrase.StateReconnecting, Amber);
            }
            var gathering = net.Gathering;
            if (gathering.LocalWaiting && !gathering.InTransit)
            {
                progress = (double)gathering.ReadyAtDoor / gathering.Total;
                return gathering.DifferentDoors
                    ? new(Phrase.DoorPartnerElsewhere, Amber)
                    : new(Phrase.DoorCount, Cyan, gathering.ReadyAtDoor, gathering.Total);
            }
            return null;
        }

        void Draw(Layers root, Status status, bool withBar)
        {
            panel = new Graphics(root);
            var unit = height / 720.0;
            var label = Assets.Class.makeText.Invoke(status.Caption.AsHaxeString(), null, true, panel);
            label.set_textColor(status.Color);
            LobbyPanel.Fit(label, width * 0.58, 0.82);
            var w = System.Math.Ceiling(System.Math.Max(242 * unit, label.textWidth * label.scaleX + 40 * unit));
            var h = System.Math.Round(44 * unit);
            panel.x = System.Math.Round((width - w) / 2);
            panel.y = System.Math.Round(23 * unit);
            label.x = System.Math.Round((w - label.textWidth * label.scaleX) / 2);
            label.y = System.Math.Round((h - label.textHeight * label.scaleY) / 2);
            Rect(panel, Background, 0.92, 0, 0, w, h);
            if (withBar)
            {
                var thickness = System.Math.Max(2, System.Math.Round(4 * unit));
                Rect(panel, Track, 1, 0, h, w, thickness);
                fill = new Graphics(panel);
                Rect(fill, status.Color, 1, 0, h, w, thickness);
            }
        }

        static void Rect(Graphics g, int color, double alpha, double x, double y, double w, double h)
        {
            g.beginFill(ref color, ref alpha);
            g.drawRect(x, y, w, h);
            g.endFill();
        }

        void Clear()
        {
            panel?.remove();
            panel = fill = null;
            shown = null;
        }
    }
}
