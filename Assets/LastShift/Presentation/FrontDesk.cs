using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace LastShift
{
    internal sealed partial class ShiftHud
    {
        private RectTransform logoPage, storyPage, homePage, playPage, findPage, settingsPage, tutorialPage, currentPage;
        private Text caption, settingsValues, lesson;
        private bool navigationLocked;
        private float pageStarted;
        private VideoPlayer openingFilm;
        private RawImage filmPicture;
        private RectTransform filmBackdrop, storySubtitles;
        private Button startFilm;
        private double lastFilmTime;
        private float lastFilmProgress;
        private bool usingStagedStory;
        private int lessonNumber;
        private RectTransform customizePage;
        private RawImage characterPreview;
        private Text castName, outfitName, castOrigin, wearLabel;
        private Button wearButton;
        private int browsingCharacter;
        private int previewedCharacter = -1;
        private const string CharacterPreference = "LastShift.Character";
        public int SelectedCharacter { get; private set; }
        private static readonly string[] Lessons = {
            "Move with the round pad or WASD. Walls block your sight. Open Work orders, find a station and use Interact.",
            "If someone vanishes, inspect what they dropped. Compare the time and room with keycard records. Discuss your evidence at the Night Audit.",
            "As the conspirator, shrink a nearby coworker. Trigger Emergency, enter a room grille, cross the basement and deliver them before either timer expires.",
            "As staff, inspect their belonging and check Security. When the emergency ends, break the upstairs anchor. Restore all three services before dawn."
        };
        private static readonly string[] Captions = {
            "Midnight. Rowan, Ellis, Mara and Jules sign in together.",
            "In the service corridor, one set of footsteps stops.",
            "Mara finds Ellis’s badge. His shift is still on the board.",
            "The emergency bell sends Jules upstairs. Below Maintenance, a stair opens.",
            "One coworker is still alive. Who will notice before dawn?"
        };

        private RectTransform Card(string title)
        {
            var card = Box(menu, title, 36, 0, 424, 494, Panel, 0, .5f);
            Label(card, title, 32, -28, 360, 60, 34, Ivory, FontStyle.Bold);
            return card;
        }

        private void MakeFrontDesk()
        {
            logoPage = Layer("Opening logo", menu);
            logoPage.gameObject.AddComponent<Image>().color = Ink;
            var mark = Box(logoPage, "Hotel key tag", 0, 58, 60, 84, Amber, .5f, .5f);
            Box(mark, "Keyhole", 0, 3, 12, 23, Ink, .5f, .5f);
            var wordmark = Label(logoPage, "THE LAST SHIFT", 0, -26, 530, 80, 52, Ivory,
                FontStyle.Bold, TextAnchor.MiddleCenter).rectTransform;
            wordmark.anchorMin = wordmark.anchorMax = wordmark.pivot = new Vector2(.5f,.5f);

            storyPage = Layer("Opening story", menu);
            filmBackdrop = Layer("Film backdrop", storyPage);
            filmBackdrop.gameObject.AddComponent<Image>().color = Color.black;
            var frame = Layer("Opening film", filmBackdrop);
            filmPicture = frame.gameObject.AddComponent<RawImage>();
            filmPicture.raycastTarget = false;
            filmPicture.enabled = false;
            var fit = frame.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 16f / 9f;
            openingFilm = storyPage.gameObject.AddComponent<VideoPlayer>();
            openingFilm.playOnAwake = false;
            openingFilm.source = VideoSource.Url;
            openingFilm.url = Application.streamingAssetsPath + "/LastShiftOpening.mp4";
            openingFilm.renderMode = VideoRenderMode.APIOnly;
            openingFilm.controlledAudioTrackCount = 1;
            if (Application.platform == RuntimePlatform.WebGLPlayer)
                openingFilm.audioOutputMode = VideoAudioOutputMode.Direct;
            else
            {
                var sound = storyPage.gameObject.AddComponent<AudioSource>();
                sound.playOnAwake = false;
                openingFilm.audioOutputMode = VideoAudioOutputMode.AudioSource;
                openingFilm.SetTargetAudioSource(0, sound);
            }
            openingFilm.prepareCompleted += FilmPrepared;
            openingFilm.loopPointReached += player => {
                if (currentPage == storyPage && !usingStagedStory) OpenPage(homePage);
            };
            openingFilm.errorReceived += (player, reason) => UseStagedStory(reason);
            startFilm = ButtonAt(filmBackdrop, "Play intro", 28, -82, 150, 46, PlayFilm);
            startFilm.gameObject.SetActive(false);
            storySubtitles = Box(storyPage, "Subtitles", 0, 32, 800, 72, Panel, .5f, 0);
            caption = Label(storySubtitles, "", 16, -5, 768, 62, 23, Ivory, FontStyle.Normal, TextAnchor.MiddleCenter);
            ButtonAt(storyPage, "Skip intro", 28, -22, 150, 46, () => OpenPage(homePage));
            homePage = Card("The Last Shift");
            ButtonAt(homePage, "Play", 32, -120, 360, 60, () => OpenPage(playPage), Blood);
            ButtonAt(homePage, "Customize", 32, -187, 360, 48, () => OpenPage(customizePage));
            ButtonAt(homePage, "Settings", 32, -242, 360, 48, () => OpenPage(settingsPage));
            ButtonAt(homePage, "Tutorial", 32, -297, 360, 48, () => OpenPage(tutorialPage));
            MakeCharacterPicker();
            playPage = Card("Play");
            ButtonAt(playPage, "Play online  ·  Locked", 32, -158, 360, 54, () => {}).interactable = false;
            ButtonAt(playPage, "Find room", 32, -294, 360, 54, () => OpenPage(findPage));
            Back(playPage, homePage);
            findPage = Card("Find room");
            Label(findPage, "Enter the code your host shared.", 32, -87, 360, 52, 22, Ivory);
            Back(findPage, playPage);
            settingsPage = Card("Settings");
            settingsValues = Label(settingsPage, "", 32, -87, 365, 76, 20, Ivory);
            ButtonAt(settingsPage, "Joystick size", 32, -180, 174, 50, () => ChangeOption("StickSize", 3, 1));
            ButtonAt(settingsPage, "Swap sides", 218, -180, 174, 50, () => ChangeOption("StickRight", 2, 0));
            ButtonAt(settingsPage, "Volume −", 32, -243, 174, 50, () => Volume(-1));
            ButtonAt(settingsPage, "Volume +", 218, -243, 174, 50, () => Volume(1));
            ButtonAt(settingsPage, "Replay intro", 32, -307, 360, 50, () => OpenPage(logoPage));
            Back(settingsPage, homePage);
            tutorialPage = Card("Staff handbook");
            lesson = Label(tutorialPage, "", 32, -96, 360, 156, 22, Ivory);
            ButtonAt(tutorialPage, "Next lesson", 32, -260, 360, 50, () => {
                lessonNumber = (lessonNumber + 1) % Lessons.Length; UpdateLesson();
            });
            Back(tutorialPage, homePage);
            UpdateLesson();
        }

        private void MakeCharacterPicker()
        {
            SelectedCharacter = CharacterCast.ValidId(PlayerPrefs.GetInt(CharacterPreference, 0));
            customizePage = Box(menu, "Customize", 0, 0, 700, 458, Panel, .5f, .5f);
            Label(customizePage, "Customize", 32, -24, 600, 52, 34, Ivory, FontStyle.Bold);
            var portrait = Region(customizePage, "Character preview", 32, -90, 226, 328);
            characterPreview = portrait.gameObject.AddComponent<RawImage>();
            characterPreview.raycastTarget = false;
            castOrigin = Label(customizePage, "", 286, -100, 380, 32, 18, Amber);
            castName = Label(customizePage, "", 286, -135, 380, 58, 40, Ivory, FontStyle.Bold);
            outfitName = Label(customizePage, "", 286, -199, 378, 64, 20, Muted);
            ButtonAt(customizePage, "Previous", 286, -265, 178, 46, () => BrowseCharacter(-1));
            ButtonAt(customizePage, "Next", 478, -265, 186, 46, () => BrowseCharacter(1));
            wearButton = ButtonAt(customizePage, "Select character", 286, -324, 378, 50, () => {
                SelectedCharacter = browsingCharacter;
                PlayerPrefs.SetInt(CharacterPreference, SelectedCharacter);
                PlayerPrefs.Save();
                UpdatePicker();
            }, Blood);
            wearLabel = wearButton.GetComponentInChildren<Text>();
            ButtonAt(customizePage, "Back", 286, -386, 378, 42, () => OpenPage(homePage));
        }

        private void BrowseCharacter(int delta)
        {
            browsingCharacter = (browsingCharacter + delta + CharacterCast.Count) % CharacterCast.Count;
            UpdatePicker();
        }

        private void UpdatePicker()
        {
            castName.text = CharacterCast.Name(browsingCharacter);
            castOrigin.text = browsingCharacter < 4 ? "Opening cast" : "Extended cast";
            outfitName.text = HotelView.OutfitDescription(browsingCharacter);
            bool wearing = SelectedCharacter == browsingCharacter;
            wearLabel.text = wearing ? "Selected" : "Select character";
            wearButton.interactable = !wearing;
        }

        private void Back(RectTransform page, RectTransform destination) =>
            ButtonAt(page, "Back", 32, -420, 360, 46, () => OpenPage(destination));

        private void OpenPage(RectTransform page)
        {
            if (navigationLocked) return;
            bool leavingStory = currentPage == storyPage;
            currentPage = page;
            if (leavingStory)
            {
                openingFilm.Stop();
                filmPicture.texture = null;
                filmPicture.enabled = false;
            }
            if (page == customizePage)
            {
                browsingCharacter = SelectedCharacter;
                previewedCharacter = -1;
                UpdatePicker();
            }
            foreach (var item in new[] {logoPage, storyPage, homePage, playPage, findPage, settingsPage, tutorialPage, customizePage})
                item.gameObject.SetActive(item == page);
            pageStarted = Time.unscaledTime;
            if (page == storyPage)
            {
                usingStagedStory = false;
                lastFilmTime = -1;
                lastFilmProgress = pageStarted;
                filmBackdrop.gameObject.SetActive(true);
                startFilm.gameObject.SetActive(false);
                storySubtitles.gameObject.SetActive(false);
                openingFilm.Prepare();
            }
            if (menuStatus != null) menuStatus.text = "";
        }

        private void FilmPrepared(VideoPlayer player)
        {
            if (currentPage != storyPage || usingStagedStory) return;
            // Browsers may require a user gesture to start media with sound.
            if (Application.platform == RuntimePlatform.WebGLPlayer)
                startFilm.gameObject.SetActive(true);
            else
                PlayFilm();
        }

        private void PlayFilm()
        {
            startFilm.gameObject.SetActive(false);
            lastFilmProgress = Time.unscaledTime;
            if (openingFilm.audioOutputMode == VideoAudioOutputMode.Direct)
            {
                openingFilm.SetDirectAudioMute(0, AudioListener.volume == 0);
                if (openingFilm.canSetDirectAudioVolume)
                    openingFilm.SetDirectAudioVolume(0, AudioListener.volume);
            }
            openingFilm.Play();
        }

        private void UseStagedStory(string reason)
        {
            if (currentPage != storyPage || usingStagedStory) return;
            usingStagedStory = true;
            Debug.LogWarning("Opening film unavailable. Showing the staged story. " + reason);
            openingFilm.Stop();
            filmPicture.texture = null;
            filmPicture.enabled = false;
            filmBackdrop.gameObject.SetActive(false);
            storySubtitles.gameObject.SetActive(true);
            pageStarted = Time.unscaledTime;
        }

        public void TickOpening(HotelView hotel)
        {
            if (!menu.gameObject.activeSelf) return;
            float elapsed = Time.unscaledTime - pageStarted;
            if (currentPage == logoPage && elapsed >= 2) OpenPage(storyPage);
            if (currentPage == storyPage)
            {
                if (!usingStagedStory)
                {
                    if (startFilm.gameObject.activeSelf) return;
                    if (openingFilm.isPrepared && openingFilm.texture != null)
                    {
                        filmPicture.texture = openingFilm.texture;
                        filmPicture.enabled = true;
                        if (openingFilm.time > lastFilmTime)
                        {
                            lastFilmTime = openingFilm.time;
                            lastFilmProgress = Time.unscaledTime;
                        }
                    }
                    if (Time.unscaledTime - lastFilmProgress < 15) return;
                    UseStagedStory("Playback stopped advancing.");
                }
                elapsed = Time.unscaledTime - pageStarted;
                if (elapsed < 30)
                {
                    caption.text = Captions[Mathf.Min(4, (int)(elapsed / 6))];
                    hotel.StageOpening(elapsed);
                    return;
                }
                OpenPage(homePage);
            }
            hotel.EndOpening();
            if (currentPage == customizePage && browsingCharacter != previewedCharacter)
            {
                characterPreview.texture = hotel.PreviewCharacter(browsingCharacter);
                previewedCharacter = browsingCharacter;
            }
        }

        private void UpdateLesson() => lesson.text = (lessonNumber + 1) + " / 4\n\n" + Lessons[lessonNumber];
        private void ChangeOption(string key, int count, int defaultValue)
        {
            PlayerPrefs.SetInt(key, (PlayerPrefs.GetInt(key, defaultValue) + 1) % count);
            ApplyControlSettings();
            PlayerPrefs.Save();
        }
        private void Volume(int step)
        {
            PlayerPrefs.SetInt("ShiftVolume", Mathf.Clamp(PlayerPrefs.GetInt("ShiftVolume", 10) + step, 0, 10));
            ApplyControlSettings();
            PlayerPrefs.Save();
        }
        private void ApplyControlSettings()
        {
            int size = Mathf.Clamp(PlayerPrefs.GetInt("StickSize", 1), 0, 2);
            bool right = PlayerPrefs.GetInt("StickRight", 0) == 1;
            var pad = (RectTransform)joystick.transform;
            pad.sizeDelta = Vector2.one * (170 + size * 36);
            pad.anchorMin = pad.anchorMax = pad.pivot = new Vector2(right ? 1 : 0, 0);
            pad.anchoredPosition = new Vector2(right ? -32 : 32, 32);
            var panel = (RectTransform)actions.Find("Action panel");
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(right ? 0 : 1, 0);
            panel.anchoredPosition = new Vector2(right ? 22 : -22, 22);
            int volume = Mathf.Clamp(PlayerPrefs.GetInt("ShiftVolume", 10), 0, 10);
            AudioListener.volume = volume / 10f;
            settingsValues.text = $"Joystick   {new[] {"Compact","Standard","Large"}[size]}   ·   {(right ? "Right" : "Left")}\nMaster volume   {volume * 10}%";
        }
    }
}
