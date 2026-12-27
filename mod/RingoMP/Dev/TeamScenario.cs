using dc;
using dc.en.inter;
using dc.pr;
using dc.tool;
using HaxeProxy.Runtime;
using ModCore.Utilities;
using RingoMP.Net;
using Serilog;

namespace RingoMP.Dev
{
    /// What two players share and owe each other. One takes an item off the ground
    /// and it leaves the other world. The client goes down and is rescued, goes down
    /// again and comes back in the next level. Then both go down and the run ends.
    public sealed class TeamScenario(CoopSession session, NetSession net, ILogger log, string name) : ScriptScenario(session, net, log, name)
    {
        const double RescueHoldSeconds = 2;
        const double RescueWindowSeconds = 31;
        const double AfterRunSeconds = 15;
        const double NextRunSeconds = 60;
        const double ItemHuntSeconds = 30;
        const double LandSeconds = 2;
        const int DropOffsetCells = 2;
        const string DroppedItem = "StartSword";
        const string ActiveAffix = "SurvivalUp";
        const string InactiveAffix = "BrutalityUp";
        const int ItemLevel = 3;
        ItemDrop? remaining;

        TeamLife Life => Net.Life;

        protected override IEnumerable<Func<bool>> Run()
        {
            Arrived();
            Log.Information("RINGO {role} first mob life={l} shared items={s}", RoleName, Net.Registry!.Mobs[0].life, Net.Items.SharedCount);
            yield return Expect("the partner said who they are", () => Net.Look.PartnerName != null);
            yield return Expect("the partner's name shows above their hero", () => Remote.gameplayLabel?.parent != null);
            foreach (var step in TakeAnItem().Concat(Rescue()).Concat(NextLevelReturn()).Concat(Wipe()))
            {
                yield return step;
            }
        }

        /// Identical weapons may land in the same cell. Only the one picked up
        /// should disappear, and its level and both affix lists must survive.
        IEnumerable<Func<bool>> TakeAnItem()
        {
            if (!IsClient)
            {
                var before = Net.Items.SharedCount;
                var first = DropSword();
                remaining = first;
                var second = DropSword();
                Check("both drops are shared", Net.Items.SharedCount == before + 2);
                Net.Items.Replay();
                yield return Expect("the partner took it from this world too", () => Net.Items.TakenByPeer == 1, ItemHuntSeconds);
                Check("only the chosen sword left", !first.destroyed && second.destroyed);
                yield break;
            }
            yield return Expect("both swords landed in this world too", () => Net.Items.PlacedByPeer == 2, ItemHuntSeconds);
            var drop = Net.Items.LastPlacedByPeer!;
            var beforePickup = Net.Items.SharedCount;
            // A fresh drop lands first and only then can be picked up.
            yield return Seconds(LandSeconds);
            Check("replay did not duplicate the drops", Net.Items.PlacedByPeer == 2);
            var saved = Loadout.Capture(drop.item);
            Check("a shared item retains its level", saved.Level == ItemLevel);
            Check("a shared item retains active and inactive affixes",
                saved.Active.Contains(ActiveAffix) && saved.Inactive.Contains(InactiveAffix));
            foreach (var step in StandAt(drop.cx, drop.cy))
            {
                yield return step;
            }
            // Items with a long press read the raw device, which a virtual pad does not
            // have, so this calls what the key press ends in.
            Check("the client can reach it", drop.canBeActivated(Main));
            drop.onActivate(Main, false);
            yield return Expect("the client picked it up", () => drop.destroyed);
            Check("the other sword remains on the client", Net.Items.SharedCount == beforePickup - 1);
            Check("the client carries the sword", Main.inventory.hasItem(DroppedItem.AsHaxeString()));
        }

        ItemDrop DropSword()
        {
            var item = InventItem.Class.fromItem.Invoke(DroppedItem.AsHaxeString(), ItemLevel);
            Main.inventory.add(item);
            Main.dropAndUpdateItem(item);
            item.clearAffixes();
            var force = true;
            item.addAffix(ActiveAffix.AsHaxeString(), ref force);
            item.addInactiveAffix(InactiveAffix.AsHaxeString());
            var drop = new ItemDrop(CurrentGame.curLevel, Main.cx + DropOffsetCells, Main.cy, item, false, Ref<bool>.Null);
            drop.init();
            return drop;
        }

        IEnumerable<Func<bool>> Rescue()
        {
            if (IsClient)
            {
                Life.GoDown();
                Check("the client is down", Life.Local == DownState.Rescuable);
                yield return Expect("the camera follows the partner", () => ReferenceEquals(CurrentGame.curLevel.viewport.tracked, Remote));
                Picture("down");
                yield return Expect("the client stood up", () => Life.Local == DownState.Standing, 20);
                yield return Expect("the camera is back on the client's hero", () => ReferenceEquals(CurrentGame.curLevel.viewport.tracked, Main));
                Check("standing up gives half the life back", Main.life == Main.maxLife / 2);
                yield break;
            }
            yield return Expect("the host saw the client go down", () => Life.Peer == DownState.Rescuable && Remote.Downed, ItemHuntSeconds);
            foreach (var step in StandAt(Remote.cx, Remote.cy))
            {
                yield return step;
            }
            yield return Expect("nearby teammate has a rescue prompt", () => Life.RescueTarget == Remote.Slot);
            // Drops bounce on landing. Put the test weapon under the rescuer
            // so an out-of-range item cannot make the focus check pass.
            remaining!.setPosCase(Main.cx, Main.cy, null, null);
            remaining.cancelVelocities();
            Check("test equipment is in range", remaining.canBeActivated(Main));
            Input.SetHeld(HeroAction.Interact, true);
            yield return Expect("holding shows progress", () => Life.RescueProgress >= 0.45);
            Check("rescue takes priority over nearby equipment", Main.focused == null && remaining is { destroyed: false });
            Check("rescue hides the recycle prompt", remaining?.largeTip?.visible != true && Remote.focused == null);
            Picture("rescue");
            Input.SetHeld(HeroAction.Interact, false);
            yield return Expect("releasing cancels progress", () => Life.RescueProgress == 0);
            Input.SetHeld(HeroAction.Interact, true);
            yield return Seconds(RescueHoldSeconds);
            Check("finishing the rescue does not recycle equipment", Main.focused == null && remaining is { destroyed: false });
            Input.SetHeld(HeroAction.Interact, false);
            yield return Expect("the host saw the client stand up", () => Life.Peer == DownState.Standing && !Remote.Downed);
            yield return Expect("normal interaction resumes after release", () => !Main.needReleaseActivate &&
                Main.focused != null && remaining?.largeTip?.visible == true, 2);
            // Capture the fully drawn tip rather than its initial fade-in.
            yield return Seconds(0.25);
            Picture("released");
        }

        IEnumerable<Func<bool>> NextLevelReturn()
        {
            yield return Seconds(3);
            if (IsClient)
            {
                Life.GoDown();
                yield return Expect("too late for a rescue", () => Life.Local == DownState.WaitingForNextLevel, RescueWindowSeconds + 2);
                Picture("expired");
            }
            else
            {
                yield return Expect("the host saw the window close", () => Life.Peer == DownState.WaitingForNextLevel, RescueWindowSeconds + 4);
                var door = Doors()[0];
                foreach (var step in StandAt(door.cx, door.cy).Concat(PressInteract()))
                {
                    yield return step;
                }
            }
            yield return NewLevel();
            Arrived();
            Check("back on their feet in the next level", Life.Local == DownState.Standing);
            yield return Expect("the partner is back too", () => Life.Peer == DownState.Standing && !Remote.Downed);
        }

        IEnumerable<Func<bool>> Wipe()
        {
            yield return Seconds(1);
            Life.GoDown();
            yield return Expect("the hero died", () => Life.Wiped && Main.life <= 0);
            yield return Seconds(AfterRunSeconds);
            // The game then waits on its death screen for a key press.
            Log.Information("RINGO {role} after the wipe: cine={c} life={l} process={p}",
                RoleName, CurrentGame?.curCine?.GetType().Name, CurrentGame?.hero?.life, dc.Main.Class.ME?.curProcess?.GetType().Name);
            if (!Net.HostLeadsStart)
            {
                yield break;
            }
            // The next run starts together too: what the host starts, the client joins.
            var oldGame = CurrentGame;
            if (!IsClient)
            {
                dc.Main.Class.ME!.launchGame(new LaunchMode.NewGame(false, false), null, null);
            }
            yield return Expect("a new run with both players", () => !ReferenceEquals(CurrentGame, oldGame) && Session.Remote != null && Net.LevelsMatch, NextRunSeconds);
        }
    }
}
