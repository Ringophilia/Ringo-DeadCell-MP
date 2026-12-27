using dc;
using dc.ui;
using HaxeProxy.Runtime;
using ModCore.Utilities;

namespace RingoMP
{
    /// Keep native input, scrolling, pointer hit areas and the game's selection effect.
    /// The roster and feedback live outside the scroller, so they never steal focus.
    public class LobbyWindow : OptionsBase
    {
        [ThreadStatic] static LobbyPage? opening;

        LobbyPage page;
        readonly Action<Choice> choose;
        readonly Func<bool> navigateBack;
        LobbyPanel? panel;
        int lastCursor = -1;
        Choice? beforePending;

        LobbyWindow(Pause? pause, LobbyPage page, Action<Choice> choose, Func<bool> navigateBack) : base(pause)
        {
            this.choose = choose;
            this.navigateBack = navigateBack;
            this.page = page;
            killOnBack = true;
            curSection = new OptionsSection.AM_Main();
            mainSection = curSection;
            Refresh(page, page.Entries[page.Find(null)].Key);
        }

        internal static LobbyWindow Open(Pause? pause, LobbyPage page, Action<Choice> choose, Func<bool> navigateBack)
        {
            // The game calls buildCurSection before the derived constructor runs.
            opening = page;
            try
            {
                return new LobbyWindow(pause, page, choose, navigateBack);
            }
            finally
            {
                opening = null;
            }
        }

        internal Choice? Focused => page != null && curWidgetId >= 0 && curWidgetId < page.Entries.Count
            ? page.Entries[curWidgetId].Key : null;

        internal LobbyPage Page => page;

        internal void Refresh(LobbyPage next, Choice? restore = null)
        {
            if (page.State.Pending == null && next.State.Pending != null)
            {
                beforePending = Focused;
            }
            var previous = page.State.Pending == null ? Focused : beforePending;
            curWidgetId = next.Find(restore ?? (page.State.RoomId == next.State.RoomId ? previous : null));
            var keepWidgets = !ReferenceEquals(next, page) && page.Entries.SequenceEqual(next.Entries);
            page = next;
            if (!keepWidgets || widgets.length != next.Entries.Count)
            {
                setSection(curSection);
            }
            DrawPanel();
        }

        public override void buildCurSection()
        {
            createScroller(1);
            var current = (page ?? opening)!;
            var entries = current.Entries;
            scrollerFlow.set_paddingTop(pixel(current.Guide ? 197 : 28));
            scrollerFlow.set_paddingBottom(pixel(7));
            scrollerFlow.set_verticalSpacing(pixel(entries.Count switch { <= 6 => 17, 7 => 12, _ => 10 }));
            foreach (var entry in entries)
            {
                var spacing = 0;
                var widget = addSimpleWidget(entry.Label.AsHaxeString(), null, new HlAction(() => choose(entry.Key)),
                    ref spacing, scrollerFlow);
                // The native pointer area normally extends into the right column.
                for (var i = 0; i < widget.children.length; i++)
                {
                    if (widget.children.getDyn(i) is dc.h2d.Interactive area)
                    {
                        area.width = Boot.Class.ME.s2d.width * 0.42;
                        area.height += pixel(4);
                        area.y -= pixel(2);
                    }
                    else if (widget.children.getDyn(i) is dc.h2d.Flow text && text.children.length > 0 &&
                        text.children.getDyn(0) is dc.h2d.Text label)
                    {
                        if (entry.Danger)
                        {
                            label.set_textColor(LobbyPanel.Coral);
                        }
                        LobbyPanel.Fit(label, Boot.Class.ME.s2d.width * 0.41);
                    }
                }
            }
        }

        public override void onQuit()
        {
            if (navigateBack?.Invoke() != true)
            {
                base.onQuit();
            }
        }

        public override void onResize()
        {
            base.onResize();
            lastCursor = -1;
        }

        public override void update()
        {
            base.update();
            if (!destroyed && page != null && curWidgetId != lastCursor)
            {
                DrawPanel();
            }
        }

        void DrawPanel()
        {
            lastCursor = curWidgetId;
            panel?.Remove();
            title.set_text(Translations.Get(Phrase.MenuMultiplayer).AsHaxeString());
            title.x = System.Math.Round((Boot.Class.ME.s2d.width - title.textWidth) / 2.0);
            panel = new LobbyPanel(root, page, curWidgetId);
        }
    }
}
