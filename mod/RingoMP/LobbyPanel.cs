using dc;
using dc.h2d;
using ModCore.Utilities;
using RingoMP.Net;

namespace RingoMP
{
    /// Extra information on the native options screen. Coordinates use a 720p canvas
    /// and the current scene width, including for narrower or wider aspect ratios.
    internal sealed class LobbyPanel
    {
        const int Navy = 0x081429;
        const int Slate = 0x182D49;
        const int Line = 0x345275;
        const int White = 0xF2F7FF;
        const int Muted = 0xACC7E5;
        const int Cyan = 0x65E4FF;
        const int Gold = 0xFFD079;
        const int Mint = 0x81F2BF;
        public const int Coral = 0xFFA290;

        readonly Graphics layer;
        readonly double width;
        readonly double x;
        readonly double panelWidth;
        readonly double unit;

        public LobbyPanel(dc.h2d.Object parent, LobbyPage page, int cursor)
        {
            var scene = Boot.Class.ME.s2d;
            unit = scene.height / 720.0;
            width = scene.width / unit;
            x = System.Math.Round(width * 0.55);
            panelWidth = System.Math.Round(width * 0.37);
            var selected = page.Entries[System.Math.Clamp(cursor, 0, page.Entries.Count - 1)];
            var state = page.State;

            layer = new Graphics(parent);
            var accent = page.Confirming ? Coral : Cyan;
            var left = width * 0.1;
            Rect(left, 100, 5, 23, accent);
            Text(page.Heading, left + 17, 111, x - left - 42, accent, 1.12);
            Rect(left, 139, page.Guide ? width * 0.82 : x - left - 40, 2, Line);
            if (page.Guide)
            {
                Guide(left);
            }
            else
            {
                Rect(x, 100, panelWidth, 473, Navy, 0.88);
                Rect(x, 100, panelWidth, 3, Line);
                Rect(x, 100, 64, 3, accent);
                Rect(x, 570, panelWidth, 3, Line);
                if (state.InRoom)
                {
                    Roster(state, page.Confirming ? page.Entries[^1].Key.Target : selected.Key.Target);
                }
                else
                {
                    Browser(page, selected);
                }
            }

            var help = page.Error ?? (page.Confirming ? page.Entries[^1].Label : selected.Help);
            if (page.Error == null && selected.Key.Action == LobbyAction.Join)
            {
                help = Translations.Get(state.Rooms.First(r => r.Id == selected.Key.Target).InRun
                    ? Phrase.JoinRunHint : Phrase.HintWaitingForHost);
            }
            if (help == null && state.Pending == null)
            {
                help = state.InRoom ? Translations.Get(state.Status) : Translations.Get(Phrase.MenuMultiplayerHelp);
            }
            if (!string.IsNullOrEmpty(help))
            {
                Text(help, width / 2, 672, width * 0.91, page.Error != null ? Coral : Muted, 0.92, centered: true);
            }
        }

        public void Remove() => layer.remove();

        void Guide(double left)
        {
            const int rowHeight = 83;
            void Row(int index, Phrase name, Phrase body, int color)
            {
                var top = 151 + index * rowHeight;
                Rect(left, top, width * 0.82, rowHeight - 4, Navy, 0.82);
                Rect(left, top, 4, rowHeight - 4, color);
                Text(Translations.Get(name), left + 24, top + 39, width * 0.16, color, 0.95);
                Text(Translations.Get(body), left + width * 0.21, top + 39, width * 0.59, White, 0.86, wrap: true);
            }
            Row(0, Phrase.GuideDoor, Phrase.GuideDoorBody, Cyan);
            Row(1, Phrase.GuideRescue, Phrase.GuideRescueBody, Mint);
            Row(2, Phrase.GuideLoot, Phrase.GuideLootBody, Gold);
            Row(3, Phrase.GuideProgress, Phrase.GuideProgressBody, Coral);
        }

        void Browser(LobbyPage page, LobbyEntry selected)
        {
            var state = page.State;
            var center = x + panelWidth / 2;
            var rooms = state.Rooms;
            var open = rooms.Count(r => r.Open && (!page.FriendsOnly || r.Friend));
            var unavailable = rooms.Count(r => !r.Open && (!page.FriendsOnly || r.Friend));
            var selectedRoom = selected.Key.Action == LobbyAction.Join ? rooms.FirstOrDefault(r => r.Id == selected.Key.Target) : null;
            var activity = state.Pending ?? (state.Refreshing ? Phrase.ListRefreshing : (Phrase?)null);
            var subtitle = activity is { } current ? Translations.Get(current) :
                Translations.Get(Phrase.AutoRefresh, LobbyNavigation.RefreshSeconds);
            if (selectedRoom != null)
            {
                Heading(Translations.Get(selectedRoom.Friend ? Phrase.FriendsRoom : Phrase.PanelRoom),
                    $"{selectedRoom.Members} / {selectedRoom.Capacity}");
                Gate(center, 294);
                CenterLine(Translations.Drawable(selectedRoom.Name), 376, White);
                CenterLine(selected.Help!, 427, Mint, 0.92);
            }
            else if (open == 0 && unavailable == 0)
            {
                Gate(center, 253);
                CenterLine(activity != null ? subtitle : Translations.Get(state.RefreshFailed ? Phrase.RefreshFailed : Phrase.ListEmpty),
                    338, state.RefreshFailed ? Coral : White, 1.08);
                if (activity == null)
                {
                    CenterLine(Translations.Get(Phrase.EmptyHint), 392, Muted, 0.85);
                }
            }
            else
            {
                Heading(Translations.Get(page.FriendsOnly ? Phrase.FriendsRoom : Phrase.PanelRooms), "");
                Count(Phrase.ListAvailable, open, 241, Mint);
                Count(Phrase.FriendsRoom, rooms.Count(r => r.Friend && r.Open), 325, Cyan);
                Count(Phrase.ListUnavailable, unavailable, 409, Muted);
            }
            Rect(x + 26, 484, panelWidth - 52, 2, Line);
            CenterLine(activity != null && rooms.Count == 0 ? "Steam" : subtitle, 527, activity != null ? Gold : Muted, 0.85);
        }

        void Count(Phrase label, int count, int y, int color)
        {
            Rect(x + 22, y - 30, panelWidth - 44, 60, Slate);
            Text(Translations.Get(label), x + 42, y, panelWidth - 144, White, 0.92);
            Text(count.ToString(), x + panelWidth - 62, y, 66, color, 1.05, centered: true);
        }

        void Roster(LobbyState state, ulong selectedId)
        {
            Heading(Translations.Get(Phrase.RoomMembers), $"{state.Members.Count} / {NetSession.MaxPlayers}");
            for (var i = 0; i < NetSession.MaxPlayers; i++)
            {
                var member = i < state.Members.Count ? state.Members[i] : null;
                var y = 215 + i * 61;
                var chosen = member?.Id == selectedId;
                var color = member == null ? Muted : chosen ? Coral : member.Owner ? Gold : Cyan;
                Rect(x + 20, y - 24, panelWidth - 40, 49, chosen ? 0x52273B : Slate, member == null ? 0.44 : 0.95);
                Rect(x + 20, y - 24, 4, 49, color, member == null ? 0.3 : 1);
                Text($"{i + 1}", x + 47, y, 30, color, 0.85, centered: true);
                var name = member == null ? Translations.Get(Phrase.SlotOpen) : Translations.Drawable(member.Name, 18);
                if (member?.Owner == true)
                {
                    name = Translations.Get(Phrase.MemberHost, name);
                }
                var you = member?.Local == true;
                Text(name, x + 73, y, panelWidth - (you || member?.PingMs != null ? 184 : 115), member == null ? Muted : White, 0.88);
                if (you)
                {
                    Text(Translations.Get(Phrase.MemberYou), x + panelWidth - 68, y, 74, Mint, 0.78, centered: true);
                }
                else if (member?.PingMs is { } ms)
                {
                    Text($"{ms} ms", x + panelWidth - 69, y, 84, Muted, 0.75, centered: true);
                }
            }
            var status = state.Level is { Length: > 0 } level && state.Connected && !state.LinkDown
                ? Translations.Get(Phrase.HintLevel, Translations.LevelName(level)) : Translations.Get(state.Status);
            CenterLine(status, 456, state.LinkDown ? Coral : state.Connected && state.Ready ? Mint : Gold, 0.88);
            Rect(x + 26, 484, panelWidth - 52, 2, Line);
            var privacy = Translations.Get(state.IsPublic ? Phrase.VisibilityPublic : Phrase.VisibilityFriends);
            var access = Translations.Get(state.Locked ? Phrase.RoomLocked : state.Full ? Phrase.RoomFull : Phrase.RoomOpen);
            CenterLine($"{privacy}   /   {access}", 527, Muted, 0.83);
        }

        void Heading(string label, string count)
        {
            var hasCount = count.Length != 0;
            Text(label, x + 30, 143, panelWidth - (hasCount ? 155 : 60), White, 1.04);
            if (hasCount)
            {
                Text(count, x + panelWidth - 67, 143, 88, Cyan, 1, centered: true);
            }
            Rect(x + 26, 178, panelWidth - 52, 2, Line);
        }

        // An original pixel gate. Rectangles keep its edges crisp at small sizes.
        void Gate(double center, double y)
        {
            Rect(center - 73, y + 41, 146, 6, Line);
            Rect(center - 51, y + 33, 102, 8, Muted);
            for (var side = -1; side <= 1; side += 2)
            {
                var edge = center + side * 36;
                Rect(edge - 7, y - 32, 14, 65, Line);
                Rect(edge - 7 - side * 5, y - 26, 4, 57, Cyan);
                Rect(edge - 10, y - 37, 20, 8, Muted);
                Rect(edge - 10, y + 25, 20, 8, Muted);
                Rect(center + side * 54 - 2, y + 6, 4, 4, Gold);
                Rect(center + side * 62 - 2, y - 17, 4, 4, Line);
                Rect(center + side * 24 - 12, y - 44, 24, 9, Line);
            }
            Rect(center - 19, y - 52, 38, 10, Muted);
            Rect(center - 26, y - 29, 52, 62, Cyan, 0.09);
            for (var i = -3; i <= 3; i++)
            {
                var half = 4 * (4 - System.Math.Abs(i));
                Rect(center - half, y - 4 + i * 5, 2 * half, 5, i <= 0 ? Gold : 0xE38C47);
            }
        }

        void Rect(double left, double top, double w, double h, int color, double opacity = 1)
        {
            layer.beginFill(ref color, ref opacity);
            layer.drawRect(System.Math.Round(left * unit), System.Math.Round(top * unit),
                System.Math.Round(w * unit), System.Math.Max(1, System.Math.Round(h * unit)));
            layer.endFill();
        }

        void CenterLine(string value, double y, int color, double scale = 1) =>
            Text(value, x + panelWidth / 2, y, panelWidth - 48, color, scale, centered: true);

        void Text(string value, double left, double middle, double limit, int color, double scale = 1,
            bool centered = false, bool wrap = false)
        {
            var text = Assets.Class.makeText.Invoke(value.AsHaxeString(), null, true, layer);
            text.set_textColor(color);
            if (wrap && text.textWidth * scale > limit * unit)
            {
                text.set_maxWidth(limit * unit / scale);
            }
            Fit(text, limit * unit, scale);
            text.x = System.Math.Round(left * unit - (centered ? text.textWidth * text.scaleX / 2 : 0));
            text.y = System.Math.Round(middle * unit - text.textHeight * text.scaleY / 2);
        }

        public static void Fit(Text text, double limit, double scale = 1)
        {
            var fit = System.Math.Min(scale, limit / System.Math.Max(1, text.textWidth));
            text.scaleX = text.scaleY = fit;
        }
    }
}
