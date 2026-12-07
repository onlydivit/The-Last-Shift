using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastShift
{
    internal sealed partial class ShiftHud
    {
        private static readonly Color Ink = new Color32(17, 19, 22, 255);
        private static readonly Color Panel = new Color32(24, 27, 31, 246);
        private static readonly Color ButtonColor = new Color32(50, 48, 47, 255);
        private static readonly Color Ivory = new Color32(241, 230, 208, 255);
        private static readonly Color Muted = new Color32(188, 185, 177, 255);
        private static readonly Color Amber = new Color32(245, 185, 107, 255);
        private static readonly Color Blood = new Color32(106, 39, 43, 255);
        private readonly Font font;
        private readonly RectTransform screen;
        private readonly RectTransform menu;
        private readonly RectTransform lobby;
        private readonly RectTransform match;
        private readonly RectTransform actions;
        private readonly RectTransform audit;
        private readonly RectTransform evidencePanel;
        private readonly RectTransform workOrdersPanel;
        private readonly RectTransform soundCaption;
        private readonly RectTransform result;
        private readonly RectTransform votes;
        private readonly InputField name;
        private readonly InputField joinCode;
        private readonly InputField message;
        private readonly Button hostButton;
        private readonly Button joinButton;
        private readonly Button practiceButton;
        private RectTransform revealCard, choicePanel;
        private Text revealText,choiceText;
        private int choiceIndex;
        public int NearbyAction(TowerOption[] options) => options.Length==0 ? 0 : options[choiceIndex%options.Length].Id;
        private TowerOption[] choices=Array.Empty<TowerOption>();
        private readonly Button startButton;
        private readonly Button interactButton;
        private readonly Button captureButton;
        private readonly Button distractionButton;
        private readonly Button maskBadgeButton;
        private readonly Button distressButton;
        private readonly Button stallButton;
        private readonly Button switchButton;
        private readonly Button auditSwitch;
        private readonly Text menuStatus;
        private readonly Text lobbyCode;
        private readonly Text lobbyPlayers;
        private readonly Text lobbyStatus;
        private readonly Text clock;
        private readonly Text role;
        private readonly Text location;
        private readonly Text jobs;
        private readonly Text incident;
        private readonly Text note;
        private readonly LogView evidence;
        private readonly LogView workOrders;
        private readonly Text auditTitle;
        private readonly LogView auditEvidence;
        private readonly LogView chat;
        private readonly Text resultTitle;
        private readonly Text resultDetails;
        private readonly ShiftJoystick joystick;
        private string voteKey;
        private bool logOpen;
        private bool workOrdersOpen;
        private MatchSnapshot workOrdersSnapshot;
        private bool inLair;
        private int distressPreset;

        public event Action<string> Host;
        public event Action<string, string> Join;
        public event Action Practice;
        public event Action StartMatch;
        public event Action Leave;
        public event Action SwitchSeat;
        public event Action Interact;
        public event Action Capture;
        public event Action<MatchAction> Act;

        public Vector2 TouchMove => joystick.Value;
        public bool IsTyping => message.isFocused;

        public ShiftHud(Transform parent)
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasObject = new GameObject("Shift interface", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440, 810);
            scaler.matchWidthOrHeight = 0.5f;
            screen = (RectTransform)canvas.transform;
            if (EventSystem.current == null)
            {
                var eventSystem = new GameObject("Interface input", typeof(EventSystem), typeof(StandaloneInputModule));
                eventSystem.transform.SetParent(parent, false);
            }

            menu = Layer("Room menu");
            MakeFrontDesk();
            name = Field(playPage, "Display name", 32, -95, 360, 50, 24);
            name.text = PlayerPrefs.GetString("LastShift.DisplayName", "");
            hostButton = ButtonAt(playPage, "Create a room", 32, -226, 360, 54, () => Host?.Invoke(DisplayName()), Blood);
            joinCode = Field(findPage, "6-character room code", 32, -145, 360, 56, 6);
            joinButton = ButtonAt(findPage, "Join room", 32, -220, 360, 54,
                () => Join?.Invoke(DisplayName(), joinCode.text.Trim().ToUpperInvariant()));
            practiceButton = ButtonAt(tutorialPage, "Try solo practice", 32, -337, 360, 54, () => Practice?.Invoke(), Blood);
            menuStatus = Label(homePage, "", 32, -353, 360, 66, 18, Amber);

            lobby = Layer("Private room");
            var lobbyCard = Box(lobby, "Room roster", 32, 0, 440, 610, Panel, 0, 0.5f);
            Label(lobbyCard, "PRIVATE ROOM", 28, -27, 384, 47, 32, Ivory, FontStyle.Bold);
            lobbyCode = Label(lobbyCard, "", 28, -86, 265, 42, 31, Amber, FontStyle.Bold);
            ButtonAt(lobbyCard, "Copy", 308, -87, 104, 42,
                () => GUIUtility.systemCopyBuffer = lobbyCode.text);
            lobbyPlayers = Label(lobbyCard, "", 28, -149, 380, 276, 22, Ivory);
            lobbyStatus = Label(lobbyCard, "", 28, -430, 380, 54, 19, Muted);
            startButton = ButtonAt(lobbyCard, "Start shift", 28, -498, 384, 47, () => StartMatch?.Invoke(), Blood);
            ButtonAt(lobbyCard, "Leave room", 28, -552, 384, 39, () => Leave?.Invoke());

            match = Layer("In game");
            var header = Box(match, "Shift status", 22, -22, 340, 182, Panel);
            clock = Label(header, "", 17, -11, 306, 42, 32, Ivory, FontStyle.Bold);
            role = Label(header, "", 17, -55, 306, 29, 22, Amber);
            location = Label(header, "", 17, -89, 306, 24, 18, Muted);
            jobs = Label(header, "", 17, -118, 306, 25, 19, Ivory);
            incident = Label(header, "", 17, -147, 306, 28, 18, Amber);
            var exit = Box(match, "Match options", -22, -22, 357, 45, Panel, 1, 1);
            ButtonAt(exit, "Work orders", 0, 0, 136, 45, () =>
            {
                workOrdersOpen = !workOrdersOpen;
                logOpen = false;
            });
            ButtonAt(exit, "Evidence", 143, 0, 113, 45, () =>
            {
                logOpen = !logOpen;
                workOrdersOpen = false;
            });
            ButtonAt(exit, "Leave", 263, 0, 94, 45, () => Leave?.Invoke());

            evidencePanel = Box(match, "Evidence log", -22, -78, 365, 280, Panel, 1, 1);
            Label(evidencePanel, "EVIDENCE", 15, -14, 333, 30, 23, Amber, FontStyle.Bold);
            evidence = Log(evidencePanel, 15, -54, 333, 214, 18);
            evidencePanel.gameObject.SetActive(false);

            workOrdersPanel = Box(match, "Work orders", -22, -78, 455, 327, Panel, 1, 1);
            Label(workOrdersPanel, "WORK ORDERS", 15, -14, 425, 30, 23, Amber, FontStyle.Bold);
            workOrders = Log(workOrdersPanel, 15, -54, 425, 254, 18);
            workOrdersPanel.gameObject.SetActive(false);
            soundCaption = Box(match, "Sound caption", 0, -22, 265, 40, Panel, 0.5f, 1);
            Label(soundCaption, "A faint sound nearby", 8, 0, 249, 40, 19, Ivory,
                FontStyle.Italic, TextAnchor.MiddleCenter);
            soundCaption.gameObject.SetActive(false);

            actions = Layer("Work actions", match);
            var controls = Box(actions, "Action panel", -22, 22, 386, 229, Panel, 1, 0);
            note = Label(controls, "", 14, -12, 354, 58, 18, Muted);
            interactButton = ButtonAt(controls, "Interact  [E]", 14, -80, 355, 46, () =>
            {
                if (inLair)
                    distressPreset = (distressPreset + 1) % HotelLayout.DistressClues.Length;
                else
                    Interact?.Invoke();
            });
            captureButton = ButtonAt(controls, "Shrink  [Q]", 14, -134, 170, 40, () => Capture?.Invoke(), Blood);
            distractionButton = ButtonAt(controls, "Emergency  [G]", 14, -134, 170, 40,
                () => Act?.Invoke(new MatchAction(ActionKind.Distraction)), Blood);
            maskBadgeButton = ButtonAt(controls, "Mask badge  [F]", 193, -134, 176, 40,
                () => Act?.Invoke(new MatchAction(ActionKind.MaskBadge)));
            distressButton = ButtonAt(controls, "Distress signal  [H]", 14, -134, 170, 40,
                () => Act?.Invoke(new MatchAction(ActionKind.Distress, distressPreset)), Blood);
            stallButton = ButtonAt(controls, "Stall ritual  [J]", 193, -134, 176, 40,
                () => Act?.Invoke(new MatchAction(ActionKind.Stall)), Blood);
            switchButton = ButtonAt(controls, "Practice: switch player  [Tab]", 14, -181, 355, 38,
                () => SwitchSeat?.Invoke());

            var pad = Region(actions, "Touch movement", 32, 32, 206, 206, 0, 0);
            pad.gameObject.AddComponent<ShiftDisc>().color = new Color(0.10f, 0.10f, 0.11f, 0.74f);
            var thumb = Region(pad, "Thumb", 0, 0, 78, 78, 0.5f, 0.5f);
            var knob = thumb.gameObject.AddComponent<ShiftDisc>();
            knob.color = new Color(0.84f, 0.71f, 0.50f, 0.92f);
            knob.raycastTarget = false;
            joystick = pad.gameObject.AddComponent<ShiftJoystick>();
            joystick.Thumb = thumb;

            audit = Box(match, "Staff meeting", 0, 0, 1000, 575, Panel, 0.5f, 0.5f);
            auditTitle = Label(audit, "", 25, -19, 930, 51, 36, Ivory, FontStyle.Bold);
            auditSwitch = ButtonAt(audit, "Switch player", 765, -20, 205, 44, () => SwitchSeat?.Invoke());
            Label(audit, "EVIDENCE", 26, -84, 470, 27, 19, Amber, FontStyle.Bold);
            auditEvidence = Log(audit, 26, -116, 470, 130, 18);
            Label(audit, "STAFF CHAT", 26, -259, 470, 28, 19, Amber, FontStyle.Bold);
            chat = Log(audit, 26, -293, 470, 123, 19);
            message = Field(audit, "Message staff", 26, -426, 363, 44, 160);
            ButtonAt(audit, "Send", 398, -426, 101, 44, SendChat);
            for (int i = 0; i < HotelLayout.QuickChats.Length; i++)
            {
                int preset = i;
                ButtonAt(audit, HotelLayout.QuickChats[i], 26 + 159 * (i % 3), -478 - 39 * (i / 3), 150, 36,
                    () => Act?.Invoke(new MatchAction(ActionKind.QuickChat, preset)))
                    .GetComponentInChildren<Text>().fontSize = 15;
            }
            Label(audit, "CAST YOUR VOTE", 537, -84, 434, 27, 19, Amber, FontStyle.Bold);
            votes = Region(audit, "Vote choices", 537, -118, 434, 420);

            result = Box(match, "Shift result", 0, 0, 660, 270, Panel, 0.5f, 0.5f);
            resultTitle = Label(result, "", 25, -23, 610, 55, 40, Amber, FontStyle.Bold, TextAnchor.MiddleCenter);
            resultDetails = Label(result, "", 45, -96, 570, 72, 25, Ivory, FontStyle.Normal, TextAnchor.MiddleCenter);
            ButtonAt(result, "Return to title", 158, -192, 344, 47, () => Leave?.Invoke(), Blood);
            SetMenu();
            choicePanel=Box(match,"Nearby actions",0,-22,360,92,Panel,.5f,1);
            choiceText=Label(choicePanel,"",8,-4,346,36,18,Ivory);
            ButtonAt(choicePanel,"Next action",8,-43,154,42,()=>{if(choices.Length>0)choiceIndex=(choiceIndex+1)%choices.Length;});
            ButtonAt(choicePanel,"Use",172,-43,178,42,()=>{if(choices.Length>0)Act?.Invoke(new MatchAction(ActionKind.Interact,choices[choiceIndex%choices.Length].Id));});
            revealCard=Layer("Private assignment",match); revealCard.gameObject.AddComponent<Image>().color=Ink;
            var card=Box(revealCard,"Shift assignment",0,0,700,250,Panel,.5f,.5f);
            revealText=Label(card,"",25,-25,650,200,28,Ivory,FontStyle.Bold,TextAnchor.MiddleCenter);
            OpenPage(logoPage);
            ApplyControlSettings();
        }

        public void SetMenu(string status = "", bool busy = false)
        {
            bool menuWasOpen = menu.gameObject.activeSelf;
            navigationLocked = false;
            menu.gameObject.SetActive(true);
            lobby.gameObject.SetActive(false);
            match.gameObject.SetActive(false);
            if (string.IsNullOrEmpty(status) || !menuWasOpen) OpenPage(homePage);
            menuStatus.rectTransform.SetParent(currentPage, false);
            menuStatus.text = status;
            navigationLocked = busy;
            hostButton.interactable = !busy;
            joinButton.interactable = !busy;
            practiceButton.interactable = !busy;
            logOpen = false;
            workOrdersOpen = false;
            workOrdersSnapshot = null;
            voteKey = null;
        }

        public void SetLobby(string code, IList<PlayerSeat> players, bool isHost, string status, bool ready = false)
        {
            menu.gameObject.SetActive(false);
            lobby.gameObject.SetActive(true);
            match.gameObject.SetActive(false);
            lobbyCode.text = code;
            var roster = new List<string>(players.Count);
            foreach (PlayerSeat seat in players)
                roster.Add(seat.Name + "  ·  " + CharacterCast.Name(seat.CharacterId));
            lobbyPlayers.text = players.Count + " / 8 STAFF\n\n" + string.Join("\n", roster);
            lobbyStatus.text = string.IsNullOrEmpty(status)
                ? isHost ? "Share this code. Start when at least four staff have joined." : "Waiting for the host to start."
                : status;
            startButton.gameObject.SetActive(isHost);
            startButton.interactable = ready && players.Count >= 4 && players.Count <= 8;
        }

        public void SetMatch(MatchSnapshot state, bool practice, string nearby, bool canInteract, bool canCapture, bool touch,
            bool heardShrink)
        {
            menu.gameObject.SetActive(false);
            lobby.gameObject.SetActive(false);
            match.gameObject.SetActive(true);
            revealCard.gameObject.SetActive(state.Tower!=null && state.Tower.Reveal>0 && state.Phase!=MatchPhase.Finished);
            if(revealCard.gameObject.activeSelf)revealText.text=(state.AmConspirator?"CONSPIRATOR · Cover job: ":"EMPLOYEE · ")+state.Tower.Job+"\n\n"+(state.AmConspirator?"Use room vents. Trigger an emergency to carry a hostage underground.":state.Tower.Brief);
            choices=state.Tower?.Options??Array.Empty<TowerOption>();choicePanel.gameObject.SetActive(choices.Length>0); if(choices.Length>0){choiceIndex%=choices.Length;choiceText.text=choices[choiceIndex].Label;}
            bool working = state.Phase == MatchPhase.Work;
            bool meeting = state.Phase == MatchPhase.Audit || state.Phase == MatchPhase.Dawn;
            bool finished = state.Phase == MatchPhase.Finished;
            actions.gameObject.SetActive(working);
            audit.gameObject.SetActive(meeting);
            result.gameObject.SetActive(finished);
            evidencePanel.gameObject.SetActive(logOpen && working);
            workOrdersPanel.gameObject.SetActive(workOrdersOpen && working);
            soundCaption.gameObject.SetActive(working && heardShrink);

            PlayerView me = Array.Find(state.Players, player => player.Id == state.MyId);
            bool captive = me != null && (me.State == PlayerState.Pocketed || me.State == PlayerState.InLair);
            inLair = me != null && me.State == PlayerState.InLair;
            int time = Mathf.Max(0, Mathf.CeilToInt(state.PhaseRemaining));
            string phase = working ? "Shift " + state.Shift : state.Phase == MatchPhase.Dawn ? "Dawn" :
                finished ? "Shift ended" : "Night Audit";
            clock.text = finished ? phase : $"{phase}   {time / 60}:{time % 60:00}";
            role.text = (state.AmConspirator ? "Conspirator" : "Employee") + (me == null ? "" : "  /  " + me.Name);
            location.text = working && me != null && me.Visible ? HotelLayout.RoomAt(me.X, me.Z) : "";
            if (state.Tower==null && working && state.AmConspirator && me != null && me.Visible && me.State == PlayerState.Active)
            {
                bool below = HotelLayout.IsLair(me.X, me.Z);
                var destination = HotelLayout.FindStation(below
                    ? (state.AmCarrier ? HotelLayout.RitualId : HotelLayout.ExitId) : HotelLayout.EntranceId);
                float dx = destination.X - me.X, dz = destination.Z - me.Z;
                // The isometric camera looks along +X,+Z. Express the bearing on the screen.
                int bearing = Mathf.RoundToInt(Mathf.Atan2(dx - dz, dx + dz) / (Mathf.PI / 4f));
                string arrow = "↑↗→↘↓↙←↖"[(bearing + 8) % 8].ToString();
                string goal = below && state.AmCarrier ? "Ritual" : "Stair";
                location.text += $"   ·   {goal} {arrow} {Mathf.CeilToInt(Mathf.Sqrt(dx * dx + dz * dz))} m";
            }
            jobs.text = $"Shift jobs cleared  {state.ShiftJobsCompleted} / {state.ShiftJobsTotal}";
            if(state.Tower!=null){role.text=(state.AmConspirator?"Conspirator · ":"Employee · ")+state.Tower.Job;location.text=state.Tower.Place;jobs.text=state.Tower.Services;}
            incident.text = state.PocketRemaining > 0
                ? state.DistractionRemaining > 0
                    ? $"Pocket {Mathf.CeilToInt(state.PocketRemaining)}s   ·   Emergency {Mathf.CeilToInt(state.DistractionRemaining)}s"
                    : (state.AmCarrier ? "Hostage escapes in " : "Break free in ") + Mathf.CeilToInt(state.PocketRemaining) + "s"
                : state.DistractionRemaining > 0 ? "Hotel emergency  " + Mathf.CeilToInt(state.DistractionRemaining) + "s"
                : state.RitualProgress > 0 ? "Ritual  " + Mathf.FloorToInt(state.RitualProgress * 100) + "%"
                : "";
            if (logOpen && working)
                evidence.Show(state.Evidence, "Investigate personal items and work stations to build the log.");
            if (workOrdersOpen && working)
                ShowWorkOrders(state);
            note.text = captive
                ? me.State == PlayerState.Pocketed ? "The spell is weakening. You’ll break free when it expires."
                    : "Send a distress signal or stall the ritual while staff look for you."
                : nearby;
            interactButton.interactable = inLair || (canInteract && !captive);
            interactButton.GetComponentInChildren<Text>(true).text = inLair ? HotelLayout.DistressClues[distressPreset] + "  ↻"
                : nearby == "Enter lair" || nearby == "Deliver hostage" ? nearby + (touch ? "" : "  [E]")
                : touch ? "Interact" : "Interact  [E]";
            captureButton.gameObject.SetActive(state.AmConspirator && !state.AmCarrier);
            captureButton.interactable = canCapture;
            distractionButton.gameObject.SetActive(state.AmCarrier);
            distractionButton.interactable = state.CanTriggerDistraction;
            maskBadgeButton.gameObject.SetActive(state.AmConspirator && !captive);
            maskBadgeButton.interactable = state.CanMaskBadge;
            maskBadgeButton.GetComponentInChildren<Text>(true).text = state.BadgeMasked ? "Badge masked" :
                state.CanMaskBadge ? touch ? "Mask badge" : "Mask badge  [F]" : "Mask spent";
            distressButton.gameObject.SetActive(inLair);
            stallButton.gameObject.SetActive(inLair);
            captureButton.GetComponentInChildren<Text>(true).text = touch ? "Shrink" : "Shrink  [Q]";
            distractionButton.GetComponentInChildren<Text>(true).text = touch ? "Emergency" : "Emergency  [G]";
            distressButton.GetComponentInChildren<Text>(true).text = touch ? "Send distress" : "Send distress  [H]";
            stallButton.GetComponentInChildren<Text>(true).text = touch ? "Stall ritual" : "Stall ritual  [J]";
            switchButton.gameObject.SetActive(practice);
            auditSwitch.gameObject.SetActive(practice);
            joystick.gameObject.SetActive(touch && !captive);

            if (meeting)
            {
                auditTitle.text = state.Phase == MatchPhase.Dawn ? "Dawn verdict" : "Night audit";
                auditEvidence.Show(state.Evidence, "No evidence recorded.");
                chat.Show(state.Chat, "Compare clues before voting.");
                message.interactable = !captive;
                BuildVotes(state);
                if (message.isFocused && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                    SendChat();
            }
            else
            {
                voteKey = null;
            }

            if (finished)
            {
                resultTitle.text = state.Outcome == MatchOutcome.Conspirators ? "The conspirators won" :
                    state.Outcome == MatchOutcome.Employees ? "The hotel survived" : "Shift abandoned";
                resultDetails.text = state.Outcome != MatchOutcome.NoContest && (state.Outcome == MatchOutcome.Employees || state.Tower!=null)
                    ? $"Conspirators identified: {state.IdentifiedConspirators} / {state.ConspiratorCount}"
                    : state.Outcome == MatchOutcome.NoContest ? "A player disconnected." : "The conspirators won the shift.";
            }
        }

        private void ShowWorkOrders(MatchSnapshot state)
        {
            if (ReferenceEquals(workOrdersSnapshot, state))
                return;
            workOrdersSnapshot = state;
            if(state.Tower!=null){workOrders.Show(state.Tower.Orders,"All services restored",followLatest:false);return;}
            var entries = new List<string>(state.ShiftJobsTotal);
            foreach (StationView view in state.Stations)
            {
                if (!view.IsAssignedJob)
                    continue;
                var station = HotelLayout.FindStation(view.Id);
                if (station == null)
                    continue;
                string status = view.JobCompleted ? "Done" : "Open";
                entries.Add($"{status}  ·  {HotelLayout.RoomAt(station.X, station.Z)} / {station.Name}");
            }
            workOrders.Show(entries.ToArray(), "Work orders are posted upstairs.", followLatest: false);
        }

        private void BuildVotes(MatchSnapshot state)
        {
            string key = state.Phase + ":" + state.MyId + ":" + string.Join(",", state.MyVotes);
            if (key == voteKey)
                return;
            voteKey = key;
            foreach (Transform child in votes)
                UnityEngine.Object.Destroy(child.gameObject);
            int row = 0;
            foreach (PlayerView player in state.Players)
            {
                if (player.Id == state.MyId)
                    continue;
                int target = player.Id;
                bool voted = Array.IndexOf(state.MyVotes, target) >= 0;
                ButtonAt(votes, voted ? "Vote selected · " + player.Name : player.Name, 0, -row * 53, 434, 44,
                    () => Act?.Invoke(new MatchAction(ActionKind.Vote, target)), voted ? Blood : ButtonColor);
                row++;
            }
        }

        private void SendChat()
        {
            string text = message.text.Trim();
            if (!message.interactable || text.Length == 0)
                return;
            Act?.Invoke(new MatchAction(ActionKind.Chat, text: text));
            message.text = "";
        }

        private string DisplayName()
        {
            string display = name.text.Trim();
            PlayerPrefs.SetString("LastShift.DisplayName", display);
            return display;
        }

        private LogView Log(RectTransform parent, float x, float y, float width, float height, int size)
        {
            RectTransform viewport = Box(parent, "Scrollable log", x, y, width, height, new Color(1, 1, 1, 0.025f));
            viewport.GetComponent<Image>().raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            Text lines = Label(viewport, "", 4, -3, width - 8, height, size, Ivory);
            lines.verticalOverflow = VerticalWrapMode.Overflow;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = lines.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 27;
            return new LogView(viewport, lines);
        }

        private sealed class LogView
        {
            private readonly RectTransform viewport;
            private readonly Text label;

            public LogView(RectTransform viewport, Text label)
            {
                this.viewport = viewport;
                this.label = label;
            }

            public void Show(string[] lines, string empty, bool followLatest = true)
            {
                string value = lines == null || lines.Length == 0 ? empty : string.Join("\n", lines);
                if (value == label.text)
                    return;
                RectTransform rect = label.rectTransform;
                bool follow = rect.anchoredPosition.y + viewport.rect.height >= rect.rect.height - 16;
                label.text = value;
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(viewport.rect.height, label.preferredHeight + 8));
                if (followLatest && follow)
                    rect.anchoredPosition = new Vector2(4, rect.rect.height - viewport.rect.height);
            }
        }

        private RectTransform Layer(string objectName, RectTransform parent = null)
        {
            var child = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
            child.SetParent(parent == null ? screen : parent, false);
            child.anchorMin = Vector2.zero;
            child.anchorMax = Vector2.one;
            child.offsetMin = Vector2.zero;
            child.offsetMax = Vector2.zero;
            return child;
        }

        private static RectTransform Region(RectTransform parent, string objectName, float x, float y,
            float width, float height, float ax = 0, float ay = 1)
        {
            var child = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
            child.SetParent(parent, false);
            child.anchorMin = child.anchorMax = child.pivot = new Vector2(ax, ay);
            child.anchoredPosition = new Vector2(x, y);
            child.sizeDelta = new Vector2(width, height);
            return child;
        }

        private static RectTransform Box(RectTransform parent, string objectName, float x, float y,
            float width, float height, Color color, float ax = 0, float ay = 1)
        {
            RectTransform rect = Region(parent, objectName, x, y, width, height, ax, ay);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private Text Label(RectTransform parent, string value, float x, float y, float width, float height,
            int size, Color color, FontStyle style = FontStyle.Normal, TextAnchor alignment = TextAnchor.UpperLeft)
        {
            var label = Region(parent, value.Length == 0 ? "Label" : value, x, y, width, height).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.text = value;
            label.alignment = alignment;
            label.supportRichText = false;
            label.raycastTarget = false;
            return label;
        }

        private Button ButtonAt(RectTransform parent, string title, float x, float y, float width, float height,
            Action click, Color? background = null)
        {
            RectTransform rect = Box(parent, title, x, y, width, height, background ?? ButtonColor);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1, 0.88f, 0.76f);
            colors.pressedColor = new Color(0.75f, 0.65f, 0.55f);
            colors.disabledColor = new Color(0.52f, 0.52f, 0.52f);
            button.colors = colors;
            button.onClick.AddListener(() => click());
            Label(rect, title, 4, 0, width - 8, height, 20, Ivory, FontStyle.Bold, TextAnchor.MiddleCenter);
            return button;
        }

        private InputField Field(RectTransform parent, string placeholder, float x, float y, float width, float height, int limit)
        {
            RectTransform rect = Box(parent, placeholder, x, y, width, height, Ink);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var input = rect.gameObject.AddComponent<InputField>();
            input.targetGraphic = image;
            input.textComponent = Label(rect, "", 11, 0, width - 22, height, 22, Ivory,
                FontStyle.Normal, TextAnchor.MiddleLeft);
            input.placeholder = Label(rect, placeholder, 11, 0, width - 22, height, 21, Muted,
                FontStyle.Italic, TextAnchor.MiddleLeft);
            input.characterLimit = limit;
            return input;
        }
    }

    internal sealed class ShiftDisc : MaskableGraphic, ICanvasRaycastFilter
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            mesh.AddVert(rect.center, color, Vector2.zero);
            const int segments = 64;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2 / segments;
                var offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * rect.width * 0.5f;
                mesh.AddVert(rect.center + offset, color, Vector2.zero);
                mesh.AddTriangle(0, 1 + (i + 1) % segments, 1 + i);
            }
        }

        public bool IsRaycastLocationValid(Vector2 point, Camera camera)
        {
            Rect rect = rectTransform.rect;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, point, camera, out var local)
                && (local - rect.center).sqrMagnitude <= rect.width * rect.width * 0.25f;
        }
    }

    internal sealed class ShiftJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform Thumb { get; set; }
        public Vector2 Value { get; private set; }
        private int? pointer;

        public void OnPointerDown(PointerEventData data)
        {
            if (pointer.HasValue)
                return;
            pointer = data.pointerId;
            OnDrag(data);
        }

        public void OnDrag(PointerEventData data)
        {
            if (pointer != data.pointerId)
                return;
            var rect = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, data.pressEventCamera, out Vector2 point))
                return;
            float travel = (rect.rect.width - Thumb.rect.width) * 0.5f;
            Value = Vector2.ClampMagnitude((point - rect.rect.center) / travel, 1);
            Thumb.anchoredPosition = Value * travel;
        }

        public void OnPointerUp(PointerEventData data)
        {
            if (pointer == data.pointerId)
                OnDisable();
        }

        private void OnDisable()
        {
            pointer = null;
            Value = Vector2.zero;
            if (Thumb != null)
                Thumb.anchoredPosition = Vector2.zero;
        }
    }
}
