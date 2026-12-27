using dc.pr;
using HaxeProxy.Runtime;
using ModCore.Utilities;
using Serilog;

namespace RingoMP.Net
{
    /// Who the other players are and what they wear: their names above their heroes,
    /// and their outfits on them, when this player's game has those outfits too.
    public sealed class PartnerLook
    {
        const string NoName = "Player";

        sealed class Worn
        {
            public string Name = "";
            public string Skin = "";
            public string Head = "";
            public RemoteHero? Dressed;
            public int LabelGroup = -1;
            public bool Downed;
        }

        readonly ILogger log;
        readonly SortedDictionary<int, Worn> peers = [];
        string? toldName;
        string? toldSkin;
        string? toldHead;
        double untilCheck;

        public PartnerLook(ILogger log) => this.log = log;

        /// The first other player's name, for what only ever has one partner.
        public string? PartnerName => peers.Values.FirstOrDefault()?.Name;

        public string? NameOf(int slot) => peers.GetValueOrDefault(slot)?.Name;

        public void ForgetPeer(int slot) => peers.Remove(slot);

        /// The others may have missed what was said before.
        public void Reset()
        {
            peers.Clear();
            NewLink();
        }

        public void NewLink()
        {
            untilCheck = 0;
            toldName = null;
            toldSkin = null;
            toldHead = null;
        }

        /// Says it again whenever it changes, as players can change outfits in a run.
        public void Send(double dt, Action<byte[]> sendReliable)
        {
            untilCheck -= dt;
            if (untilCheck > 0)
            {
                return;
            }
            var user = Game.Class.ME?.user;
            if (user == null)
            {
                return;
            }
            untilCheck = 0.5;
            var ownName = Steamworks.SteamAPI.IsSteamRunning() ? Steamworks.SteamFriends.GetPersonaName() : NoName;
            var ownSkin = user.heroSkin?.ToString() ?? "";
            var ownHead = user.heroHeadSkin?.ToString() ?? "";
            if (ownName == toldName && ownSkin == toldSkin && ownHead == toldHead)
            {
                return;
            }
            (toldName, toldSkin, toldHead) = (ownName, ownSkin, ownHead);
            sendReliable(Packet.Build(PacketType.Look, w =>
            {
                w.Write(ownName);
                w.Write(ownSkin);
                w.Write(ownHead);
            }));
        }

        public void OnLook(int slot, BinaryReader reader)
        {
            var worn = new Worn { Name = reader.ReadString(), Skin = reader.ReadString(), Head = reader.ReadString() };
            if (peers.TryGetValue(slot, out var existing) && existing.Skin == worn.Skin && existing.Head == worn.Head)
            {
                worn.Dressed = existing.Dressed;
            }
            peers[slot] = worn;
            log.Information("RINGO player {p} wears {s} with {h}", slot, worn.Skin, worn.Head);
        }

        // When several players stand in the same doorway their full names would
        // cover each other. The lowest slot carries one short tag for the group.
        public void Update(CoopSession coop)
        {
            var grouped = 0;
            for (var i = 0; i < coop.Remotes.Count; i++)
            {
                var remote = coop.RemoteAt(i);
                if (remote.Away || remote._level == null || !peers.ContainsKey(remote.Slot))
                {
                    continue;
                }
                var bit = 1 << remote.Slot;
                var group = 0;
                if ((grouped & bit) == 0)
                {
                    group = bit;
                    for (var j = i + 1; j < coop.Remotes.Count; j++)
                    {
                        var other = coop.RemoteAt(j);
                        var otherBit = 1 << other.Slot;
                        if ((grouped & otherBit) == 0 && !other.Away && other._level != null && peers.ContainsKey(other.Slot)
                            && System.Math.Abs(remote.cx - other.cx) <= 5 && System.Math.Abs(remote.cy - other.cy) <= 1)
                        {
                            group |= otherBit;
                        }
                    }
                    grouped |= group;
                }
                UpdateLabel(remote, group);
            }
        }

        void UpdateLabel(RemoteHero remote, int group)
        {
            if (remote.Away || remote._level == null || !peers.TryGetValue(remote.Slot, out var worn))
            {
                return;
            }
            if (!ReferenceEquals(worn.Dressed, remote))
            {
                worn.Dressed = remote;
                Dress(remote, worn.Skin, worn.Head);
            }
            // A new level or an outfit change builds the hero's graphics again.
            var missing = remote.gameplayLabel?.parent == null;
            if (missing || worn.LabelGroup != group || worn.Downed != remote.Downed)
            {
                worn.LabelGroup = group;
                worn.Downed = remote.Downed;
                var caption = group == 0 || group == 1 << remote.Slot
                    ? Translations.Drawable(worn.Name, 16)
                    : string.Join("  ", Enumerable.Range(0, NetSession.MaxPlayers)
                        .Where(slot => (group & 1 << slot) != 0).Select(slot => $"P{slot + 1}"));
                if (missing)
                {
                    remote.setGameplayLabel(caption.AsHaxeString(), Ref<int>.Null);
                }
                else
                {
                    remote.gameplayLabel!.set_text(caption.AsHaxeString());
                }
                remote.gameplayLabel?.set_textColor(remote.Downed ? 0xFFA290 : remote.Slot == 0 ? 0xFFD079 : 0xB1EEFF);
            }
            if (remote.gameplayLabel is { } name)
            {
                name.visible = group != 0;
            }
        }

        /// What this player has not unlocked may need assets this game lacks.
        void Dress(RemoteHero remote, string skin, string head)
        {
            var meta = Game.Class.ME?.user?.itemMeta;
            if (meta == null)
            {
                return;
            }
            var wornSkin = skin is { Length: > 0 } && meta.hasUnlockedItem(skin.AsHaxeString()) ? skin : null;
            var wornHead = head is { Length: > 0 } && meta.hasUnlockedItem(head.AsHaxeString()) ? head : null;
            if (wornSkin == null && wornHead == null)
            {
                log.Information("RINGO the partner's outfit is not unlocked here");
                return;
            }
            remote.Outfit = (wornSkin?.AsHaxeString(), wornHead?.AsHaxeString());
            try
            {
                remote.Redress();
                log.Information("RINGO the partner's hero now wears {s} with {h}", wornSkin, wornHead);
            }
            catch (Exception e)
            {
                remote.Outfit = null;
                log.Warning("RINGO could not dress the partner's hero: {e}", e.Message);
            }
        }
    }
}
