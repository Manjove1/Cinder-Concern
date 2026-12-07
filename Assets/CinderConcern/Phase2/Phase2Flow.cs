using System.Collections;
using System.Collections.Generic;
using CinderConcern.Phase0;
using CinderConcern.Phase1;
using CinderConcern.Phase3;
using CinderConcern.Save;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CinderConcern.Phase2
{
    /// <summary>
    /// Sector map, node flow, and the single save slot.
    /// Salvage stays on the run. Requisition is written only as its own meta total.
    /// Overdrive uses the chassis weight class. Surplus still scales duration and cooldown.
    /// A death fails the run and pays requisition. Sector jump is the success of a cleared sector.
    /// </summary>
    public sealed class Phase2Flow : MonoBehaviour
    {
        enum View
        {
            Choose,
            Combat,
            Event,
            HazardTell,
            HazardDone,
            PassiveChoice,
            RareReplace,
            SectorJump,
            Failed,
        }

        static readonly Key[] Digits =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5,
            Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9,
        };

        readonly List<SectorModifierId> modifiers = new List<SectorModifierId>();

        // Event salvage uses SaveData.salvage. The slot file keeps requisition, not this wallet.
        SaveData salvage;
        Phase3Session economy;
        EventResolver events;
        MechController mech;
        MechHealth health;
        HeatSystem heat;
        TargetingComponent targeting;
        Phase1Hud hud;
        WeaponBase[] weapons;
        SectorMap map;
        SectorEffect effect = SectorEffect.Identity;
        NodeData current;
        NodeData[] offers = new NodeData[0];
        NodeData[] afterOffer = new NodeData[0];
        bool afterJump;
        int lastPayout;
        GameObject encounter;
        GameObject generatedArena;
        ArenaRoom combatRoom;
        View view = View.Choose;
        int sector = 1;
        int seed;
        int roomSalt;
        int nodesCleared;
        int menuIndex;
        int stickY;
        int alive;
        float fade;
        float hazardTimer;
        bool busy;
        bool completing;
        bool awaitingJump;

        public static void Install(GameObject host, MechController mech, MechInput input, Transform muzzle)
        {
            Phase3SelfTest.Report();
            Phase2SelfTest.Report();
            if (host == null || mech == null || input == null || muzzle == null)
            {
                Debug.LogError("Phase 2: sector install is missing a reference.");
                return;
            }

            Phase2Flow flow = host.GetComponent<Phase2Flow>();
            if (flow == null)
                flow = host.AddComponent<Phase2Flow>();
            flow.Boot(mech);
        }

        void Boot(MechController mechController)
        {
            mech = mechController;
            health = mech.GetComponent<MechHealth>();
            salvage = new SaveData();
            economy = new Phase3Session(salvage);
            events = new EventResolver(salvage, health, modifiers);
            heat = mech.GetComponent<HeatSystem>();
            targeting = mech.GetComponent<TargetingComponent>();
            hud = GetComponent<Phase1Hud>();
            weapons = mech.GetComponentsInChildren<WeaponBase>(true);
            Phase1Bootstrap.SetRunFailedHandler(OnPlayerDown);

            GameObject dummy = GameObject.Find("Target Dummy");
            if (dummy != null)
                Destroy(dummy);

            if (!Restore(RunSave.Read()))
            {
                if (map != null)
                    map.DestroyAssets();
                BeginNewRun();
            }

            SetPlaying(false);
        }

        void OnDestroy()
        {
            Phase1Bootstrap.ClearRunFailedHandler(OnPlayerDown);
        }

        void Update()
        {
            if (health != null && health.Alive && effect.RegenPerSecond > 0f)
                health.Restore(effect.RegenPerSecond * Time.deltaTime);
            if (economy != null)
                economy.Tick(Time.deltaTime, view == View.Combat && !busy, mech, health, heat, weapons, targeting);

            if (hud != null)
                hud.ShowReticle = view == View.Combat && !busy;

            if (view != View.Combat)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (busy)
                return;

            if (view == View.HazardTell)
            {
                hazardTimer -= Time.deltaTime;
                if (hazardTimer <= 0f)
                    ResolveHazard();
                return;
            }

            if (view != View.Combat)
                ReadMenu();
        }

        void BeginNewRun()
        {
            sector = 1;
            nodesCleared = 0;
            lastPayout = 0;
            if (economy != null)
                economy.ResetRun();
            seed = Phase2Tuning.SeedFor(sector);
            roomSalt = NewRoomSalt();
            modifiers.Clear();
            awaitingJump = false;
            map = SectorMapGenerator.Build(sector, seed);
            OpenOffer(new[] { map.Entry });
            PushFeel();
            WriteSave();
            Debug.Log("Phase 2: new run, sector 1.");
        }

        bool Restore(RunSaveData data)
        {
            if (data == null || data.Version != RunSave.Version || data.Sector < 1)
                return false;

            sector = data.Sector;
            seed = data.Seed != 0 ? data.Seed : Phase2Tuning.SeedFor(sector);
            roomSalt = data.RoomSalt != 0 ? data.RoomSalt : seed;
            nodesCleared = Mathf.Max(0, data.NodesCleared);
            modifiers.Clear();
            if (data.ModifierIds != null)
            {
                for (int i = 0; i < data.ModifierIds.Length; i++)
                    SectorRules.TryAdd(modifiers, (SectorModifierId)data.ModifierIds[i]);
            }

            map = SectorMapGenerator.Build(sector, seed);
            if (mech != null && !string.IsNullOrEmpty(data.ChassisId))
                mech.TrySelectChassis(data.ChassisId);
            if (economy != null)
            {
                economy.Read(data);
                economy.ApplyHeat(heat);
                economy.ApplyOverdrive(mech, data);
            }

            if (health != null && data.PlayerHp > 0f)
                health.SetHp(data.PlayerHp);
            if (heat != null)
                heat.Load(data.Heat, data.Overheated == 1);

            PushFeel();
            if (data.AwaitingJump == 1)
            {
                OpenJump();
                ResumeEconomy(data);
                Debug.Log("Phase 2: resumed at the sector jump.");
                return true;
            }

            NodeData[] resumed = map.FindMany(data.OfferedNodeIds);
            if (resumed == null || resumed.Length == 0)
                return false;

            OpenOffer(resumed);
            ResumeEconomy(data);
            Debug.Log("Phase 2: resumed sector " + sector + " at the next choice.");
            return true;
        }

        void OnPlayerDown(MechHealth _)
        {
            StopAllCoroutines();
            busy = false;
            completing = false;
            SetPlaying(false);
            Silence();
            lastPayout = economy != null
                ? economy.PayDeath(sector, nodesCleared)
                : RunEconomy.DeathPayout(sector, nodesCleared);
            RunSave.Delete();
            if (hud != null)
                hud.NotifyDeath(string.Empty);
            view = View.Failed;
            fade = 0f;
            Debug.Log("Phase 2: run failed.");
        }

        IEnumerator Enter(NodeData node)
        {
            busy = true;
            SetPlaying(false);
            yield return Fade(1f);
            ClearEncounter();
            current = node;
            if (mech != null && node != null)
                mech.PlaceAt(node.Entry.LocalPosition, 0f);
            PrepareNode();
            yield return Fade(0f);
            busy = false;
            OpenPlay();
        }

        void PrepareNode()
        {
            if (current == null)
                return;

            PresentArena(current);
            switch (current.NodeType)
            {
                case NodeType.Combat:
                case NodeType.SectorEnd:
                    SpawnFight();
                    SetEnemiesActive(false);
                    view = View.Combat;
                    break;
                case NodeType.Event:
                case NodeType.FactionOutpost:
                    menuIndex = 0;
                    if (events != null)
                        events.Present(current.Event);
                    view = View.Event;
                    break;
                case NodeType.Hazard:
                    encounter = Phase2Encounter.SpawnHazardVolume();
                    view = View.HazardTell;
                    break;
            }
        }

        void OpenPlay()
        {
            if (current == null)
                return;

            if (current.NodeType == NodeType.Combat || current.NodeType == NodeType.SectorEnd)
            {
                SetEnemiesActive(true);
                SetPlaying(true);
                if (alive <= 0)
                    RequestFinish();
                return;
            }

            if (current.NodeType == NodeType.Hazard)
                hazardTimer = Phase2Tuning.HazardTellSeconds;

            SetPlaying(false);
        }

        void SpawnFight()
        {
            SpawnBill bill = SectorRules.Bill(
                SectorRules.AlertSteps(nodesCleared, effect.RelayRecovered),
                effect.RangedWeight,
                effect.CountScale);
            encounter = Phase2Encounter.SpawnCombat(
                health,
                bill,
                SectorRules.StatMultiplier(sector),
                effect.AggressionDamage,
                effect.FireRate,
                OnEnemyDown,
                combatRoom);
            alive = bill.Total;
        }

        void OnEnemyDown(MechHealth dead)
        {
            if (economy != null && dead != null)
            {
                EnemyMechController enemy = dead.GetComponent<EnemyMechController>();
                if (enemy != null)
                    economy.GrantKill(enemy.Archetype, effect.SalvageDrop);
                economy.NotifyKill();
            }

            alive--;
            if (alive <= 0)
                RequestFinish();
        }

        void ResolveHazard()
        {
            float told = Phase2Tuning.HazardTellSeconds;
            if (health != null && health.Alive && HazardTell.DamageAllowed(told, told))
            {
                float scale = economy != null ? economy.HazardScale : 1f;
                health.ApplyDamage(Phase2Tuning.HazardDamage * scale);
            }
            if (health == null || !health.Alive)
                return;

            if (current != null && SectorRules.TryAdd(modifiers, current.HazardModifier))
                Debug.Log("Phase 2: " + current.HazardModifier + " is active for the rest of the sector.");
            PushFeel();
            menuIndex = 0;
            view = View.HazardDone;
        }

        void ConfirmEvent()
        {
            if (events == null || !events.Choose(menuIndex))
                return;

            PushFeel();
            RequestFinish();
        }

        void ConfirmChoice()
        {
            if (offers == null || menuIndex < 0 || menuIndex >= offers.Length || offers[menuIndex] == null)
                return;

            StartCoroutine(Enter(offers[menuIndex]));
        }

        IEnumerator DoJump()
        {
            busy = true;
            SetPlaying(false);
            yield return Fade(1f);
            SectorRules.JumpSector(modifiers, ref sector, ref nodesCleared);
            seed = Phase2Tuning.SeedFor(sector);
            if (map != null)
                map.DestroyAssets();
            map = SectorMapGenerator.Build(sector, seed);
            if (mech != null && map.Entry != null)
                mech.PlaceAt(map.Entry.Entry.LocalPosition, 0f);
            OpenOffer(new[] { map.Entry });
            PushFeel();
            WriteSave();
            Debug.Log("Phase 2: jumped to sector " + sector + ". Modifiers cleared.");
            yield return Fade(0f);
            busy = false;
        }

        void RequestFinish()
        {
            if (completing)
                return;

            completing = true;
            StartCoroutine(FinishNode());
        }

        IEnumerator FinishNode()
        {
            busy = true;
            SetPlaying(false);
            Silence();
            yield return Fade(1f);
            ClearEncounter();
            nodesCleared++;
            if (economy != null && current != null)
                economy.GrantClear(current, effect.SalvageDrop);

            bool jump = current != null && current.NodeType == NodeType.SectorEnd;
            NodeData[] next = jump || map == null ? new NodeData[0] : map.Next(current);
            if (!jump && (next == null || next.Length == 0))
            {
                Debug.LogError("Phase 2: the cleared node has no next choice.");
                jump = true;
            }

            bool choice = economy != null && current != null && current.PassiveChoice;
            if (choice)
                economy.BeginChoice(sector, Hardpoints());
            if (choice && economy.HasChoice)
            {
                afterJump = jump;
                afterOffer = next ?? new NodeData[0];
                menuIndex = 0;
                view = View.PassiveChoice;
            }
            else if (jump)
                OpenJump();
            else
                OpenOffer(next);

            PushFeel();
            WriteSave();
            yield return Fade(0f);
            completing = false;
            busy = false;
        }

        void OpenOffer(NodeData[] nodes)
        {
            offers = nodes ?? new NodeData[0];
            menuIndex = 0;
            awaitingJump = false;
            view = View.Choose;
        }

        void OpenJump()
        {
            offers = new NodeData[0];
            menuIndex = 0;
            awaitingJump = true;
            view = View.SectorJump;
        }

        void ResumeEconomy(RunSaveData data)
        {
            if (data == null || economy == null || data.EconomyView == 0)
                return;

            afterJump = data.AwaitingJump == 1;
            afterOffer = offers ?? new NodeData[0];
            menuIndex = 0;
            view = data.EconomyView == 2 ? View.RareReplace : View.PassiveChoice;
        }

        void ConfirmPassive()
        {
            if (economy == null)
                return;

            AcceptResult result = economy.AcceptChoice(menuIndex, Hardpoints());
            if (result.Kind == AcceptKind.NeedsReplace)
            {
                menuIndex = 0;
                view = View.RareReplace;
                WriteSave();
                return;
            }

            FinishEconomy();
        }

        void ConfirmReplace()
        {
            if (economy == null)
                return;

            int slots = economy.Loadout.RareCount;
            if (menuIndex == slots)
                economy.DeclinePending();
            else
                economy.ReplacePending(menuIndex);
            FinishEconomy();
        }

        void FinishEconomy()
        {
            if (afterJump)
                OpenJump();
            else
                OpenOffer(afterOffer);
            PushFeel();
            WriteSave();
        }

        int Hardpoints()
        {
            if (mech == null || mech.Chassis == null)
                return 0;
            return mech.Chassis.HardpointCount;
        }

        string PassiveLabel(int index)
        {
            if (economy == null)
                return "Find";
            PassiveDef def = PassiveCatalog.Get(economy.ChoiceAt(index));
            if (def.Id == PassiveId.None)
                return "Find";
            return def.Name + "   " + def.Rarity;
        }

        string PassiveDetail(int index)
        {
            if (economy == null)
                return string.Empty;
            PassiveDef def = PassiveCatalog.Get(economy.ChoiceAt(index));
            if (def.Id == PassiveId.None)
                return string.Empty;
            if (def.Shape == PassiveShape.Rare && !string.IsNullOrEmpty(def.Weapon))
                return def.Blurb + "   " + def.Weapon;
            return def.Blurb;
        }

        string ReplaceLabel(int index)
        {
            if (economy == null)
                return "Decline";
            int slots = economy.Loadout.RareCount;
            if (index == slots)
                return "Decline   +" + EconomyTuning.RareDeclineSalvage + " salvage";
            PassiveDef def = PassiveCatalog.Get(economy.Loadout.RareAt(index));
            return def.Id == PassiveId.None ? "Empty hardpoint" : "Replace " + def.Name;
        }

        void PushFeel()
        {
            effect = SectorEffects.Resolve(modifiers);
            if (mech != null)
            {
                mech.SetFeelScale(new ChassisFeelScale
                {
                    LegTurnRate = effect.LegTurn,
                    CorrectiveStrength = effect.Corrective,
                    LateralThrust = effect.LateralThrust,
                    AirControlStrength = effect.AirControl,
                });
                mech.SetOverdriveScales(effect.OverdriveDuration, effect.OverdriveCooldown);
            }

            if (heat != null)
                heat.GenerationScale = effect.HeatGeneration;
        }

        void WriteSave()
        {
            var data = new RunSaveData
            {
                Version = RunSave.Version,
                Sector = sector,
                Seed = seed,
                NodesCleared = nodesCleared,
                AwaitingJump = awaitingJump ? 1 : 0,
                OfferedNodeIds = IdsOf(offers),
                ModifierIds = IdsOf(modifiers),
                PlayerHp = health != null ? health.Hp : 0f,
                Heat = heat != null ? heat.Heat : 0f,
                Overheated = heat != null && heat.Overheated ? 1 : 0,
                ChassisId = mech != null && mech.Chassis != null ? mech.Chassis.ChassisID : "Driftwork",
                RoomSalt = roomSalt,
            };
            bool economyOpen = view == View.PassiveChoice || view == View.RareReplace;
            if (economyOpen)
            {
                data.AwaitingJump = afterJump ? 1 : 0;
                data.OfferedNodeIds = IdsOf(afterOffer);
                data.EconomyView = view == View.RareReplace ? 2 : 1;
            }

            if (economy != null)
                economy.CopyTo(data, mech);
            RunSave.Write(data);
        }

        static string[] IdsOf(NodeData[] nodes)
        {
            if (nodes == null)
                return new string[0];

            var ids = new string[nodes.Length];
            for (int i = 0; i < nodes.Length; i++)
                ids[i] = nodes[i] != null ? nodes[i].NodeId : string.Empty;
            return ids;
        }

        static int[] IdsOf(List<SectorModifierId> ids)
        {
            var values = new int[ids.Count];
            for (int i = 0; i < ids.Count; i++)
                values[i] = (int)ids[i];
            return values;
        }

        void SetPlaying(bool on)
        {
            if (mech != null)
                mech.enabled = on;
            if (weapons == null)
                return;

            for (int i = 0; i < weapons.Length; i++)
            {
                if (weapons[i] != null)
                    weapons[i].enabled = on;
            }
        }

        void SetEnemiesActive(bool on)
        {
            if (encounter == null)
                return;

            EnemyMechController[] enemies = encounter.GetComponentsInChildren<EnemyMechController>(true);
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] != null)
                    enemies[i].enabled = on;
            }
        }

        void Silence()
        {
            SetEnemiesActive(false);
        }

        void PresentArena(NodeData node)
        {
            ArenaThemeData theme = ArenaThemeCatalog.ForSector(sector);
            if (node != null && ArenaGenerator.IsGenerated(node.NodeType, node.ArenaId))
            {
                ArenaData data = ArenaGenerator.Generate(ArenaGenerator.SeedFor(roomSalt, node.NodeId));
                if (data != null && data.Root != null)
                {
                    ArenaBuilder.ApplyTheme(data.Root, data.Room, theme);
                    if (generatedArena != null)
                        Destroy(generatedArena);
                    generatedArena = data.Root;
                    combatRoom = data.Room;
                    Phase0Bootstrap.SetAuthoredArenaActive(false);
                    return;
                }
            }

            Phase0Bootstrap.SetAuthoredArenaActive(true);
            if (generatedArena != null)
                Destroy(generatedArena);
            generatedArena = null;
            combatRoom = null;
        }

        static int NewRoomSalt()
        {
            int salt = System.Environment.TickCount;
            salt ^= System.Guid.NewGuid().GetHashCode();
            if (salt == 0)
                salt = 1;
            return salt;
        }

        void ClearEncounter()
        {
            if (encounter != null)
                Destroy(encounter);
            encounter = null;
            alive = 0;
            Phase0Bootstrap.SetAuthoredArenaActive(true);
            if (generatedArena != null)
                Destroy(generatedArena);
            generatedArena = null;
            combatRoom = null;
        }

        IEnumerator Fade(float target)
        {
            float start = fade;
            float duration = Phase2Tuning.FadeSeconds;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                fade = Mathf.Lerp(start, target, duration <= 0f ? 1f : Mathf.Clamp01(t / duration));
                yield return null;
            }

            fade = target;
        }

        void ReadMenu()
        {
            int count = OptionCount();
            if (count <= 0)
                return;

            int move = ReadMove();
            if (move != 0)
                menuIndex = (menuIndex + move + count) % count;

            int digit = ReadDigit(count);
            if (digit >= 0)
            {
                menuIndex = digit;
                Activate();
                return;
            }

            if (PointerPressed(count) || ConfirmPressed())
                Activate();
        }

        void Activate()
        {
            switch (view)
            {
                case View.Choose:
                    ConfirmChoice();
                    break;
                case View.Event:
                    ConfirmEvent();
                    break;
                case View.HazardDone:
                    RequestFinish();
                    break;
                case View.PassiveChoice:
                    ConfirmPassive();
                    break;
                case View.RareReplace:
                    ConfirmReplace();
                    break;
                case View.SectorJump:
                    StartCoroutine(DoJump());
                    break;
                case View.Failed:
                    RunSave.Delete();
                    Phase1Bootstrap.ReloadActive();
                    break;
            }
        }

        int OptionCount()
        {
            switch (view)
            {
                case View.Choose:
                    return offers != null ? offers.Length : 0;
                case View.Event:
                    return events != null && events.IsPresented ? 2 : 0;
                case View.HazardDone:
                case View.SectorJump:
                case View.Failed:
                    return 1;
                case View.PassiveChoice:
                    return economy != null ? economy.ChoiceCount : 0;
                case View.RareReplace:
                    return economy != null ? economy.Loadout.RareCount + 1 : 1;
                default:
                    return 0;
            }
        }

        int ReadMove()
        {
            int move = 0;
            if (KeyDown(Key.UpArrow) || KeyDown(Key.W) || Pad(pad => pad.dpad.up.wasPressedThisFrame))
                move -= 1;
            if (KeyDown(Key.DownArrow) || KeyDown(Key.S) || Pad(pad => pad.dpad.down.wasPressedThisFrame))
                move += 1;

            if (Gamepad.current != null)
            {
                float y = Gamepad.current.leftStick.y.ReadValue();
                int dir = y > 0.55f ? -1 : y < -0.55f ? 1 : 0;
                if (dir == 0)
                    stickY = 0;
                else if (dir != stickY)
                {
                    stickY = dir;
                    move += dir;
                }
            }

            return move;
        }

        static int ReadDigit(int count)
        {
            if (Keyboard.current == null)
                return -1;

            int limit = Mathf.Min(count, Digits.Length);
            for (int i = 0; i < limit; i++)
            {
                if (Keyboard.current[Digits[i]].wasPressedThisFrame)
                    return i;
            }

            return -1;
        }

        bool PointerPressed(int count)
        {
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
                return false;

            Vector2 pointer = Mouse.current.position.ReadValue();
            var point = new Vector2(pointer.x, Screen.height - pointer.y);
            for (int i = 0; i < count; i++)
            {
                if (!OptionRect(i, count).Contains(point))
                    continue;

                menuIndex = i;
                return true;
            }

            return false;
        }

        static bool ConfirmPressed()
        {
            if (KeyDown(Key.Enter) || KeyDown(Key.NumpadEnter) || KeyDown(Key.Space))
                return true;
            return Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame;
        }

        static bool KeyDown(Key key)
        {
            return Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;
        }

        static bool Pad(System.Func<Gamepad, bool> read)
        {
            return Gamepad.current != null && read(Gamepad.current);
        }

        void OnGUI()
        {
            DrawCombatLine();
            if (view == View.HazardTell)
                DrawTell();
            else if (view != View.Combat)
                DrawPanel();
            DrawFade();
            DrawModifiers();
        }

        void DrawCombatLine()
        {
            if (view != View.Combat || current == null)
                return;

            string drive = string.Empty;
            if (mech != null && mech.Chassis != null)
                drive = "   " + OverdriveIdentity.Label(mech.Chassis.WeightClass, mech.OverdriveActive);
            string text = "S" + sector
                + "   " + current.DisplayName
                + "   " + Mathf.Max(0, alive) + " left"
                + "   " + AlertLine()
                + "   enemy x" + SectorRules.StatMultiplier(sector).ToString("0.00")
                + drive;
            GUI.Label(new Rect(16f, Screen.height - 156f, 860f, 22f), text);
        }

        void DrawTell()
        {
            string name = HazardName();
            var rect = new Rect((Screen.width - 560f) * 0.5f, Screen.height * 0.5f - 50f, 560f, 90f);
            GUI.Box(rect, GUIContent.none);
            GUI.Label(new Rect(rect.x + 16f, rect.y + 14f, 520f, 24f), "HAZARD   " + name);
            GUI.Label(new Rect(rect.x + 16f, rect.y + 40f, 520f, 24f), "Brace. The hit comes after the tell.");
        }

        void DrawPanel()
        {
            int count = OptionCount();
            float width = 560f;
            float top = (Screen.height - (150f + count * 48f)) * 0.5f;
            var panel = new Rect((Screen.width - width) * 0.5f, top, width, 150f + count * 48f);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x + 16f, panel.y + 12f, width - 32f, 24f), PanelTitle());
            GUI.Label(new Rect(panel.x + 16f, panel.y + 36f, width - 32f, 40f), PanelBody());
            GUI.Label(new Rect(panel.x + 16f, panel.y + 78f, width - 32f, 20f), AlertLine());
            GUI.Label(new Rect(panel.x + 16f, panel.y + 98f, width - 32f, 20f), "Arrows or stick, Enter or A, click, or 1-9.");

            for (int i = 0; i < count; i++)
            {
                Rect row = OptionRect(i, count);
                bool selected = i == menuIndex;
                GUI.color = selected ? new Color(0.95f, 0.78f, 0.35f) : new Color(0.85f, 0.87f, 0.9f);
                GUI.Box(row, GUIContent.none);
                GUI.color = Color.white;
                GUI.Label(new Rect(row.x + 10f, row.y + 2f, row.width - 16f, 20f), (i + 1) + "   " + OptionLabel(i));
                GUI.Label(new Rect(row.x + 28f, row.y + 20f, row.width - 36f, 18f), OptionDetail(i));
            }
        }

        void DrawFade()
        {
            if (fade <= 0.01f)
                return;

            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void DrawModifiers()
        {
            float width = 360f;
            float x = Mathf.Max(16f, Screen.width - width - 16f);
            float y = 16f;
            GUI.Label(new Rect(x, y, width, 20f), "SECTOR MODIFIERS");
            y += 18f;
            if (modifiers.Count == 0)
                GUI.Label(new Rect(x, y, width, 20f), "None");
            else
            {
                for (int i = 0; i < modifiers.Count; i++)
                {
                    SectorModifierData data = SectorModifierCatalog.Find(modifiers[i]);
                    string line = data != null ? data.DisplayName + "   " + data.EffectLine : modifiers[i].ToString();
                    GUI.color = data != null && data.Polarity == ModifierPolarity.Negative
                        ? new Color(1f, 0.45f, 0.35f)
                        : new Color(0.55f, 0.95f, 0.6f);
                    GUI.Label(new Rect(x, y, width, 20f), line);
                    y += 18f;
                }
            }

            GUI.color = Color.white;
            y += 22f;
            int salvageCount = economy != null ? economy.Salvage : 0;
            int requisition = economy != null ? economy.Requisition : 0;
            GUI.Label(new Rect(x, y, width, 20f), "Salvage  " + salvageCount);
            GUI.Label(new Rect(x, y + 18f, width, 20f), "Requisition  " + requisition);
        }

        string PanelTitle()
        {
            switch (view)
            {
                case View.Event:
                    return "Event";
                case View.HazardDone:
                    return HazardName();
                case View.PassiveChoice:
                    return "Salvage find";
                case View.RareReplace:
                    return "Hardpoints full";
                case View.SectorJump:
                    return "Sector " + sector + " clear";
                case View.Failed:
                    return "Run failed";
                default:
                    return "SECTOR " + sector;
            }
        }

        string PanelBody()
        {
            switch (view)
            {
                case View.Event:
                    return events != null ? events.Prompt : string.Empty;
                case View.HazardDone:
                    return "It holds for the rest of the sector.";
                case View.SectorJump:
                    return "Modifiers clear on the jump. Enemy health and damage rise.";
                case View.Failed:
                    return "Requisition +" + lastPayout + ". Salvage is not converted. A new run starts at sector 1.";
                case View.PassiveChoice:
                    return "Pick one. Duplicates resolve on their own.";
                case View.RareReplace:
                    return economy != null && economy.LastNote.Length > 0
                        ? economy.LastNote
                        : "Swap a hardpoint, or decline for salvage.";
                default:
                {
                    string note = economy != null ? economy.LastNote : string.Empty;
                    return note.Length > 0 ? note : "Choose the next node.";
                }
            }
        }

        string OptionLabel(int index)
        {
            switch (view)
            {
                case View.Choose:
                    return offers != null && index < offers.Length && offers[index] != null
                        ? offers[index].DisplayName
                        : "Node";
                case View.Event:
                    if (events == null)
                        return string.Empty;
                    if (index == 0)
                        return events.LabelA;
                    if (index == 1)
                        return events.LabelB;
                    return string.Empty;
                case View.HazardDone:
                    return "Continue";
                case View.PassiveChoice:
                    return PassiveLabel(index);
                case View.RareReplace:
                    return ReplaceLabel(index);
                case View.SectorJump:
                    return "Jump to sector " + (sector + 1);
                default:
                    return "New run";
            }
        }

        string OptionDetail(int index)
        {
            switch (view)
            {
                case View.Choose:
                    if (offers == null || index >= offers.Length || offers[index] == null)
                        return string.Empty;
                    return Hint(offers[index]);
                case View.PassiveChoice:
                    return PassiveDetail(index);
                case View.RareReplace:
                    return index == (economy != null ? economy.Loadout.RareCount : 0)
                        ? "Keep the loadout. Take salvage."
                        : "This hardpoint changes.";
                case View.Event:
                    return string.Empty;
                case View.SectorJump:
                    return "Sector " + (sector + 1) + " enemy stats x" + SectorRules.StatMultiplier(sector + 1).ToString("0.00");
                case View.Failed:
                    return "Enter, A, or click";
                default:
                    return "Leave the hazard";
            }
        }

        string HazardName()
        {
            if (current == null)
                return "Hazard";
            SectorModifierData data = SectorModifierCatalog.Find(current.HazardModifier);
            return data != null ? data.DisplayName : "Hazard";
        }

        string AlertLine()
        {
            int steps = SectorRules.AlertSteps(nodesCleared, effect.RelayRecovered);
            int span = effect.RelayRecovered ? Phase2Tuning.AlertNodesSlowed : Phase2Tuning.AlertNodes;
            int remain = span - (nodesCleared % span);
            float percent = steps * Phase2Tuning.AlertCountStep * 100f;
            return "Alert " + steps + "   +" + percent.ToString("0") + "% count   next step in " + remain;
        }

        static string Hint(NodeData node)
        {
            if (node == null)
                return string.Empty;

            string mark = node.Marker == NodeMarker.Elite
                ? "   ELITE"
                : node.Marker == NodeMarker.Siege ? "   SIEGE" : string.Empty;
            switch (node.NodeType)
            {
                case NodeType.Combat:
                    return "Combat" + mark;
                case NodeType.Event:
                    return "Event   a choice" + mark;
                case NodeType.Hazard:
                    return "Hazard   telegraphed" + mark;
                case NodeType.FactionOutpost:
                    return "Faction outpost   one offer" + mark;
                case NodeType.SectorEnd:
                    return "Sector end   clear the gate" + mark;
                default:
                    return node.NodeType + mark;
            }
        }

        static Rect OptionRect(int index, int count)
        {
            const float width = 528f;
            const float row = 48f;
            float block = 150f + count * row;
            float top = (Screen.height - block) * 0.5f + 124f;
            float x = (Screen.width - 560f) * 0.5f + 16f;
            return new Rect(x, top + index * row, width, row - 6f);
        }
    }
}
