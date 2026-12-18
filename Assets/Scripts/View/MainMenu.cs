using System;
using UnityEngine;
using UnityEngine.UI;

namespace BlockOut.View
{
    /// <summary>
    /// The main menu: the title, a Play button, the list of levels with the stars earned on each, and the sound and
    /// music switches. It only draws and reports a choice; the <see cref="GameManager"/> decides what happens next.
    /// </summary>
    public static class MainMenu
    {
        private const int Columns = 5;
        private const float TileWidth = 150f;
        private const float TileHeight = 180f;
        private const float TileGap = 20f;

        /// <summary>
        /// Builds the menu under <paramref name="parent"/> and returns its root. <paramref name="stars"/> is the best
        /// result on each level (0 to 3), <paramref name="unlocked"/> says which levels may be played, and
        /// <paramref name="continueIndex"/> is the level the big Play button starts.
        /// </summary>
        public static GameObject Build(Transform parent, int[] stars, bool[] unlocked, int continueIndex, Action<int> onPlay)
        {
            // The sky covers everything behind it, and takes the clicks so the board underneath cannot be touched.
            Sprite sky = Skin.Find("background");
            Image backdrop = UiFactory.Box("MainMenu", parent, sky != null ? Color.white : Palette.Background, sky);
            backdrop.type = Image.Type.Simple;
            backdrop.raycastTarget = true;
            UiFactory.Stretch(backdrop.rectTransform);
            Transform root = backdrop.transform;

            BuildTitle(root);
            BuildPlayButton(root, stars, continueIndex, onPlay);
            BuildLevelList(root, stars, unlocked, onPlay);
            BuildSwitches(root);

            Text credit = UiFactory.Label("Credit", root, "Sounds & music: Kenney (kenney.nl), CC0", 24,
                new Color(1f, 1f, 1f, 0.8f));
            UiFactory.AddOutline(credit);
            UiFactory.Place(credit.rectTransform, new Vector2(0f, -600f), new Vector2(800f, 40f));
            return backdrop.gameObject;
        }

        private static void BuildTitle(Transform root)
        {
            // The game's own lettering. Without that picture, the old gold banner with plain text.
            Sprite logo = Skin.Find("logo");
            if (logo != null)
            {
                Image mark = UiFactory.Box("Logo", root, Color.white, logo);
                mark.type = Image.Type.Simple;
                mark.preserveAspect = true;
                UiFactory.Place(mark.rectTransform, new Vector2(0f, 450f), new Vector2(520f, 334f));
            }
            else
            {
                Sprite banner = Skin.Find("banner_gold");
                if (banner != null)
                {
                    Image plate = UiFactory.Box("TitleBanner", root, Color.white, banner);
                    UiFactory.Place(plate.rectTransform, new Vector2(0f, 450f), new Vector2(780f, 160f));
                }

                Text title = UiFactory.Label("Title", root, "Block Out!", 92, Palette.Ink);
                UiFactory.Place(title.rectTransform, new Vector2(0f, 455f), new Vector2(740f, 130f));
            }

            Text subtitle = UiFactory.Label("Subtitle", root, "Slide every block out through its door", 34, Color.white);
            UiFactory.AddOutline(subtitle);
            UiFactory.Place(subtitle.rectTransform, new Vector2(0f, 262f), new Vector2(860f, 50f));
        }

        private static void BuildPlayButton(Transform root, int[] stars, int continueIndex, Action<int> onPlay)
        {
            bool started = false;
            foreach (int s in stars) started |= s > 0;

            string label = !started ? "Play" : continueIndex >= 0 ? "Continue" : "Play again";
            int target = Mathf.Max(0, continueIndex);

            Button play = UiFactory.Button("Play", root, label, new Vector2(0f, 150f), new Vector2(460f, 120f),
                () => Pressed(() => onPlay(target)), "green");
            play.GetComponentInChildren<Text>().fontSize = 56;

            if (started && continueIndex >= 0)
            {
                Text hint = UiFactory.Label("Hint", root, "Level " + (target + 1), 30, Color.white);
                UiFactory.AddOutline(hint);
                UiFactory.Place(hint.rectTransform, new Vector2(0f, 68f), new Vector2(400f, 40f));
            }
        }

        private static void BuildLevelList(Transform root, int[] stars, bool[] unlocked, Action<int> onPlay)
        {
            Text heading = UiFactory.Label("LevelsHeading", root, "Levels", 44, Color.white);
            UiFactory.AddOutline(heading);
            UiFactory.Place(heading.rectTransform, new Vector2(0f, 6f), new Vector2(400f, 60f));

            int count = stars.Length;
            for (int i = 0; i < count; i++)
            {
                int row = i / Columns;
                int inRow = Mathf.Min(Columns, count - row * Columns);
                int column = i % Columns;
                float x = (column - (inRow - 1) * 0.5f) * (TileWidth + TileGap);
                float y = -120f - row * (TileHeight + TileGap);
                BuildTile(root, i, stars[i], unlocked[i], new Vector2(x, y), onPlay);
            }
        }

        private static void BuildTile(Transform root, int index, int stars, bool open, Vector2 position, Action<int> onPlay)
        {
            Sprite panel = Skin.Find("panel_white");
            Image tile = UiFactory.Box("Level" + (index + 1), root, open ? Color.white : new Color(0.78f, 0.8f, 0.86f),
                panel != null ? panel : Sprites.Rounded);
            tile.raycastTarget = true;
            UiFactory.Place(tile.rectTransform, position, new Vector2(TileWidth, TileHeight));

            var button = tile.gameObject.AddComponent<Button>();
            button.targetGraphic = tile;
            button.interactable = open;
            var colors = button.colors;
            colors.highlightedColor = new Color(0.9f, 0.96f, 1f);
            colors.pressedColor = new Color(0.75f, 0.85f, 1f);
            colors.disabledColor = Color.white; // the tile is tinted by hand, so the Button must not tint it again
            button.colors = colors;
            if (open)
            {
                button.onClick.AddListener(() => Pressed(() => onPlay(index)));
                tile.gameObject.AddComponent<PressFeedback>();
            }

            Color ink = open ? Palette.Ink : new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, 0.45f);
            Text number = UiFactory.Label("Number", tile.transform, (index + 1).ToString(), 70, ink);
            UiFactory.Place(number.rectTransform, new Vector2(0f, 28f), new Vector2(TileWidth, 90f));

            if (!open)
            {
                Sprite lockArt = Skin.Find("icon_lock");
                if (lockArt != null)
                {
                    Image padlock = UiFactory.Box("Lock", tile.transform, Color.white, lockArt);
                    padlock.type = Image.Type.Simple;
                    padlock.preserveAspect = true;
                    UiFactory.Place(padlock.rectTransform, new Vector2(0f, -52f), new Vector2(48f, 48f));
                }

                return;
            }

            Sprite lit = Skin.Find("star_filled");
            Sprite dark = Skin.Find("star_empty");
            if (lit == null || dark == null) return;

            for (int s = 0; s < 3; s++)
            {
                Image star = UiFactory.Box("Star" + s, tile.transform, Color.white, s < stars ? lit : dark);
                star.type = Image.Type.Simple;
                UiFactory.Place(star.rectTransform, new Vector2((s - 1) * 40f, -52f), Vector2.one * 38f);
            }
        }

        private static void BuildSwitches(Transform root)
        {
            var music = UnityEngine.Object.FindFirstObjectByType<MusicManager>();
            BuildSwitch(root, "Sound", new Vector2(-190f, -435f), () => !Sfx.Muted, on => Sfx.Muted = !on);
            BuildSwitch(root, "Music", new Vector2(190f, -435f), () => music == null || !music.Muted,
                on => { if (music != null) music.Muted = !on; });
        }

        private static void BuildSwitch(Transform root, string name, Vector2 position, Func<bool> isOn, Action<bool> set)
        {
            Text label = UiFactory.Label(name + "Label", root, name, 38, Color.white);
            UiFactory.AddOutline(label);
            UiFactory.Place(label.rectTransform, position + new Vector2(0f, 60f), new Vector2(300f, 50f));

            Sprite onArt = Skin.Find("toggle_on");
            Sprite offArt = Skin.Find("toggle_off");
            Image face = UiFactory.Box(name + "Switch", root, Color.white, isOn() ? onArt : offArt);
            face.type = Image.Type.Simple;
            face.preserveAspect = true;
            face.raycastTarget = true;
            UiFactory.Place(face.rectTransform, position + new Vector2(0f, -15f), new Vector2(150f, 80f));

            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() =>
            {
                bool now = !isOn();
                set(now);
                face.sprite = now ? onArt : offArt;
                Sfx.Play(SfxId.ButtonClick);
            });
            face.gameObject.AddComponent<PressFeedback>();
        }

        private static void Pressed(Action action)
        {
            Sfx.Play(SfxId.ButtonClick);
            action();
        }
    }
}
