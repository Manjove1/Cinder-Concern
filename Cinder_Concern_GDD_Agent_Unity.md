# Cinder Concern — AI Agent GDD (Unity 6.6+)

**Purpose:** Machine-optimized design document for AI coding agents (Aura, Claude Code, Cursor, etc.).
**Engine:** Unity 6.6+
**Companion to:** `Cinder_Concern_GDD_Consolidated.md`.
**Rule:** Feed agents **one phase at a time**. Never the entire document.

**Unit note:** Chassis assets store linear values in centimetres (Unreal-style uu). Runtime conversion is `ToTuning()` × 0.01, producing Unity metres. Agents must author asset fields in centimetres (Driftwork MaxSpeed = 800, not 8). Do not write raw metres into the asset. First-guess values; Phase 0 feel tuning will adjust them.

---

## 0. Quick Reference (Always Include)

| Item | Value |
|------|-------|
| Engine | Unity 6.6+ |
| Genre | Solo-dev third-person mech roguelite |
| Core loop | FTL-style sector node maps → hub/carrier → chassis/weapon selection → mid-run passives |
| Feel target | Middle of **Sim-Weight + Agile-Action + Arcade-Energy** (internal terms only — never use real franchise names) |
| Dual input | Gamepad + Keyboard/Mouse from launch |
| Currencies | Salvage (in-run) / Requisition (meta) |
| Factions | Meridian Compact (heavy) vs Kestrel Dominion (agile) |
| Player | Free Concern salvage runners |
| V1 Mystery | The Broker's War |

**Chassis roster (v1):** Anvil, Warden (Heavy) · Driftwork (Medium, starter) · Sparrow, Harrier (Light) · Chimera (late dual-rep unlock)
**Weapon roster (v1):** Chainsaw, Widowmaker, Needler, Lance, Buzzsaw, Hailstorm
**Enemy archetypes (v1):** Rusher, Ranged Attacker, Attention Grabber
**Uncommon passives (v1, 10):** Coolant Vent, Quick Lock, Momentum Kill, Scavenger's Instinct, Hair Trigger, Second Wind, Salvage Magnet, Overcharge Coils, Hazard Ward, Adaptive Plating
**Rare passives (v1, 6):** Turret Mount (Chainsaw), Fire Control Link (Widowmaker), Swarm Pod (Needler), Sentry Optic (Lance), Reactive Blade (Buzzsaw), Suppression Drone (Hailstorm)

---

## 1. LOCKED SYSTEMS (Do Not Reinvent)

These systems are finalized. Agents must implement them exactly and must not replace or "improve" them without explicit human instruction.

### 1.1 Movement — Corrective Circle
- Aim (`Look` action) and walking direction (`Move` action) are **fully decoupled**.
- Body facing is a third derived value.
- On direction change the mech performs a short **corrective circle**: continues applying thrust primarily along current facing while yawing toward the new direction at chassis turn rate → visible curved path.
- Primary expression of **Sim-Weight**.
- Differentiation = `LegTurnRate` + `CorrectiveStrength` per chassis (both fields on `ChassisData`).
- Near-zero movement input → body slowly eases toward aim direction (tunable).
- `MomentumRetention` is a rate-limited bleed of planar speed toward a floor on heading change. A full-stick 180° must cost speed, but the drop must spread over multiple frames (mass, not a hitch). `MomentumBleedRate` is the rate limit. Lower retention bleeds more: Anvil > Driftwork > Sparrow.

### 1.2 Camera — Pure Aim-Driven
- Camera is controlled exclusively by the `Look` action. No dependency on body facing or the corrective circle.
- Body facing and corrective-circle turning occur completely independently underneath the camera — the player should see the mech body rotating during direction changes while the camera stays under direct control.
- Phase 0 implementation is the custom `AimCameraRig` (LateUpdate, SphereCast collision). Parameters: follow offset ~6 m, ~0.1 s lag, 0.6 right-shoulder bias, pitch limits +70° / –45°.
- Collision: follow distance shortens on world geometry contact, recovers with damping when clear. Collision is resolved against the lagged position, not the desired position.
- **No auto-recentering** — camera never snaps toward body facing.
- Cinemachine is not required for Phase 0. Do not replace `AimCameraRig` unless explicitly instructed.

### 1.3 Torso / Legs — Full Independent Torso
- **Legs (root transform):** corrective-circle movement model (Sim-Weight).
- **Torso (upper body + weapons):** independently tracks aim direction at its own faster turn rate.
- Weapons and muzzle positions are parented to / driven by the **torso**, not the legs.
- Heavy chassis = slower leg + moderately slower torso. Light chassis = faster leg + very snappy torso.
- Shots originate from the torso muzzle. A reticle that matches the shot is a Phase 1 requirement; Phase 0 has no reticle.

### 1.4 Jump Jets
- Held ability (`JumpJet` action).
- Spool-up (rocket feel — thrust ramps from 0 to full over ~0.3 s).
- Spool-down on key release and on fuel exhaustion (ramp toward 0 over ~0.15–0.25 s). Do not hard-cut spool in one frame.
- When falling + fuel remaining: thrust first fights gravity (decelerates fall), only begins climbing after vertical velocity ≈ 0.
- Hover ceiling (chassis-dependent). Ceiling is a gravity braking curve \(v_\max = \sqrt{2 g \Delta h}\), substepped. It is not a teleport. A missed ground ray is “no ground,” not a height to subtract.
- No ground means no ceiling (chosen Phase 0 behaviour). A kill plane or respawn handles real falls.
- Slight horizontal air control (relative to aim direction). Air control is an acceleration; with no air drag the chassis converges toward MaxSpeed. Distinct feel is in the first 1–2 s after launch.
- Corrective circle **suspended** while airborne.
- Feet/legs align to aim direction while flying.
- Baseline (Driftwork): 3 s fuel / 5 s grounded refill.
- Fuel refills only while genuinely grounded. Chassis swap must not grant a full tank.
- Landing settle exists in code (`LandingRestVelocity`, `LandingSettleRate`) but is currently unobservable — nothing outside the motor consumes the ramped velocity. Do not invent a visible settle until the camera or impact cue is specified.

### 1.5 Chassis Data (`ChassisData : ScriptableObject`)
- All per-chassis movement, torso, and jump-jet tunables live here.
- Runtime swapping required (`ApplyChassisData(ChassisData data)` on `MechController`).
- Asset fields use PascalCase. Linear values are centimetres; `ToTuning()` converts by 0.01 at runtime.
- **Required fields:**

  **Identity**
  - `DisplayName` (string)
  - `ChassisID` (string) — e.g. "Driftwork", "Anvil", "Sparrow"
  - `WeightClass` (enum: Heavy / Medium / Light)

  **Movement — Legs**
  - `MaxSpeed` (float, cm/s) — Driftwork baseline 800
  - `Acceleration` (float, cm/s²) — Driftwork baseline 1500
  - `LegTurnRate` (float) — degrees/s, Driftwork baseline 90
  - `CorrectiveStrength` (float) — influences turn radius width
  - `AlignmentThreshold` (float) — degrees, when to exit corrective mode
  - `MomentumRetention` (float, 0–1) — rate-limited bleed floor on heading change
  - `MomentumBleedRate` (float, m/s²) — rate limit for the bleed
  - `LowSpeedPivotAssist` (float) — turn-rate multiplier under MaxSpeed × 0.25

  **Movement — Torso**
  - `TorsoTurnRate` (float) — deg/s, generally higher than leg (Driftwork first-guess: 120–150)

  **Jump Jets**
  - `JumpJetFuelDuration` (float) — seconds
  - `JumpJetRefillTime` (float) — seconds while grounded
  - `JumpJetSpoolUpTime` (float) — seconds
  - `JumpJetSpoolDownTime` (float) — seconds on release and fuel-out
  - `JumpJetVerticalThrust` (float, cm/s²)
  - `JumpJetLateralThrust` (float, cm/s²)
  - `JumpJetHoverCeiling` (float) — height above ground in metres (runtime)
  - `JumpJetAirControlStrength` (float)

  **Future-proof (can be empty / default in Phase 0)**
  - `MechMeshPrefab` (GameObject reference)
  - `HardpointCount` (int) — used in Phase 3 for Rare passive limits

### 1.6 Overdrive
- **Phase 0 stand-in:** Button press (`Overdrive` action), 3.2 s duration, 9 s cooldown. Boosts `LegTurnRate` (×1.6), `TorsoTurnRate` (×1.4), `MaxSpeed` (×1.15), jump air control (+25%). Visual feedback required in greybox (KickFov). Audio is optional until Phase 6.
- **Phase 3 final identity (by weight class):**
  - Heavy (Anvil, Warden) → Armor / Momentum
  - Medium (Driftwork) → Weapons
  - Light (Sparrow, Harrier) → Speed / Agility
- No secondary resource pool. Heat is the only gating resource for weapons.

### 1.7 Enemy Movement
- All enemies use **simplified movement only**: acceleration + turn rate (different values from player).
- **No corrective circle, no independent torso, no jump jets, no Overdrive** — ever.
- This rule applies to Rushers, Ranged Attackers, Attention Grabbers, Faction Commanders, and the Rival alike.

---

## 2. Global Agent Rules

- Dual input (gamepad + KBM) from the first input setup. Use Unity's New Input System with a single `InputActionMap` named "Mech" containing groups and two control schemes (gamepad, KBM). Both schemes active from launch.
- Actions: `Move` (Vector2), `Look` (Vector2), `JumpJet` (hold), `FirePrimary` (button), `FireSecondary` (button), `Overdrive` (button), plus chassis-select actions used by the Phase 0 human checkpoint (cycle previous/next, and direct selects for the three baseline chassis).
- Never invent new systems, currencies, or movement models.
- Prefer data-driven values on `ChassisData : ScriptableObject` over hard-coded numbers.
- Chassis asset linear fields are centimetres. `ToTuning()` converts by 0.01 to Unity metres at runtime. Do not author raw metres into the asset.
- When a phase is finished, summarize what was created and list values that still need human tuning.
- Human checkpoints are **not** for the agent to mark complete.
- Self-tests must not run in player builds. Gate them behind `#if UNITY_EDITOR` or a development flag.

---

## 3. Phase 0 — Foundation & Feel Prototype

**Goal:** Prove the core control feel before building anything else.

**Context for the agent:**
Build the third-person mech controller. All systems listed in Section 1 (LOCKED) must be implemented exactly. Dual input from the start.

**Agent tasks:**
1. Set up Unity New Input System (`InputActionAsset`) with a single "Mech" `InputActionMap`, groups, and two control schemes (gamepad, KBM). Actions as listed in Section 2. Both schemes active from launch.
2. Create `MechController : MonoBehaviour` on the player `GameObject`. Implement corrective-circle leg turning driven by `ChassisData` values. Call `ApplyChassisData(ChassisData data)` for runtime swap.
3. Implement Pure Aim-Driven camera as `AimCameraRig` (follow offset ~6 m, ~0.1 s lag, right-shoulder bias, pitch limits +70°/–45°, collision shortening with lag recovery, no auto-recentering). Do not require Cinemachine.
4. Implement Full Independent Torso (legs = corrective circle, torso independently tracks aim at `TorsoTurnRate`, weapons parented to torso).
5. Implement Jump Jets exactly as locked (spool-up, spool-down, fight-gravity, gravity braking ceiling, air control, feet-align-to-aim while airborne, fuel 3 s / 5 s refill, no free fuel on swap).
6. Create `ChassisData : ScriptableObject` with all required fields in PascalCase. Implement `ApplyChassisData()` for runtime swapping. Include `WeightClass`.
7. Implement Overdrive Phase 0 stand-in (button, 3.2 s / 9 s, listed multipliers, visual feedback).
8. Create three `ChassisData` assets for the human checkpoint: Driftwork (baseline), one heavy (Anvil or Warden), one light (Sparrow or Harrier). Author linear fields in centimetres.
9. Grey-box arena + static target dummy. Placeholder fire from torso muzzle. Arena must have a kill plane or respawn so a real fall is recoverable. Grounded detection must treat a supported capsule as grounded even if the centre ray misses.

**Driftwork baseline values (asset centimetres; runtime metres = value × 0.01):**

| Field | Asset value | Runtime |
|---|---|---|
| MaxSpeed | 800 | 8 m/s |
| Acceleration | 1500 | 15 m/s² |
| LegTurnRate | 90 °/s | — |
| TorsoTurnRate | 120–150 °/s | — |
| JumpJetFuelDuration | 3.0 s | — |
| JumpJetRefillTime | 5.0 s | — |
| JumpJetSpoolUpTime | 0.3 s | — |
| JumpJetVerticalThrust | 2400 | 24 m/s² |
| JumpJetLateralThrust | 1400–1600 | 14–16 m/s² |
| JumpJetHoverCeiling | 5.0 m | — |
| HardpointCount | 3 | — |
| WeightClass | Medium | — |

**Do not:**
- Couple aim to body facing
- Add auto-camera recentering
- Use Rigidbody for the main movement if it fights the corrective circle — CharacterController or a custom kinematic approach is preferred
- Start combat damage, enemies, UI, or economy systems
- Author raw metres into chassis asset linear fields
- Grant fuel on chassis swap
- Hard-cut spool on release or fuel-out
- Run self-tests in player builds

**Human checkpoint:**
- Corrective circle reads as weight on legs, torso stays on aim
- Jump Jets feel like rockets with hover ceiling (fight-gravity phase is visible)
- Chassis swap (Driftwork / Anvil / Sparrow) produces distinct feel
- Both gamepad and KBM feel viable
- Overdrive feels like a clear temporary agility surge

**Acceptance criteria:**
- *Agent-verifiable:* All Section 1 systems present, `ChassisData` drives all values, runtime swap works via `ApplyChassisData`, dual input schemes active from launch, placeholder fire originates from torso muzzle, Overdrive multipliers apply/expire on cooldown, pitch limits enforced, self-test gated out of player builds
- *Human-only:* Feel matches Sim-Weight + Agile-Action + Arcade-Energy target

---

## 4. Phase 1 — Core Combat Loop

**Goal:** Basic shoot → hit → destroy loop with heat and simplified enemies.

**Context for the agent:**
Phase 0 movement suite remains fully active. Enemies use simplified movement only (Section 1.7).

**Agent tasks:**
1. Heat system: resource 0–100, ballistic +8/shot, missile +15/shot, cools 10/s idle, disabled at 100 until cooled to 50.
2. `WeaponBase : MonoBehaviour` — two concrete types: `BallisticWeapon` (instant raycast, no lock) and `MissileWeapon` (requires lock, homes to target). Both parented to/driven by the torso.
3. `TargetingComponent : MonoBehaviour` — cone overlap per FixedUpdate (30° half-angle, 30 m range) driven by **torso/aim direction** (not raw camera). Scoring: `(1 - normalizedAngleToCrosshair) * distanceWeight`. Exposes `CurrentLockTarget`. States: `NoLock → Acquiring (0.5s) → Locked`. Breaks on cone/range exit.
4. `EnemyMechController : MonoBehaviour` — simplified movement only (acceleration + turn rate). States: `Approach, Strafe, Retreat (<25% HP), Fire`. No corrective circle, no independent torso, no jump jets.
5. Damage model: simple HP pool. `OnMechDestroyed` event (UnityEvent or C# delegate) — other systems bind to this later.
6. Basic hit feedback (screen shake, hit sound stub).
7. Basic retry loop on player death.
8. Reticle that matches where shots go. Shots originate from the torso muzzle; the reticle is the aim point.

**Do not:**
- Give enemies corrective circle / independent torso / jump jets
- Implement full weapon roster polish (Phase 5)
- Add Salvage, node map, or hub

**Human checkpoint:**
- Shooting from independent torso feels correct (reticle matches where shots go)
- Enemies are readable and appropriately simpler than the player
- Heat creates meaningful decisions (not just a cooldown timer)
- Full Phase 0 movement suite feels good under combat pressure

**Acceptance criteria:**
- *Agent-verifiable:* Heat builds/cools/disables at 100, lock-on driven by torso aim, enemies use simplified movement only, `OnMechDestroyed` fires and is subscribable, retry loop works
- *Human-only:* Combat feels good with the Phase 0 movement suite active

---

## 5. Phase 2 — Sector Node Map & Event Flow

**Goal:** FTL-style node map and sector flow.

**Context for the agent:**
Full Phase 0 movement + Phase 1 combat remain active. Combat nodes inherit the complete movement suite.

**Agent tasks:**
1. `NodeData : ScriptableObject` — fields: node type (enum: Combat / Event / Hazard / FactionOutpost / SectorEnd), arena reference, event reference, entry/exit connectors.
2. Sector map generator: branching graph of `NodeData` nodes, at least one choice point per sector. Start with a small fixed branch count before randomizing.
3. Node types: combat (reuses `EnemyMechController` + cover), event (binary/light multi-choice UI), hazard, faction outpost.
4. Baseline per combat node: **10 enemies, mixed** — 8 Rusher + 1 Ranged Attacker + 1 Attention Grabber.
5. **Sector Alert Level** (within-sector, count-based): every 2–3 nodes cleared, +12–15% to enemy *count* for remaining nodes in that sector, 8:1:1 ratio maintained.
6. **Sector-to-sector baseline** (across-sector, stat-based): each new sector's enemy *HP/damage* +12–15% compounding. Multipliers: S1=1.00×, S2≈1.13×, S3≈1.28×, S4≈1.44×, S5≈1.63×.
7. `SectorModifierData : ScriptableObject` — positive or negative. Applied for remainder of current sector only, clears on sector-jump. All 10 launch modifiers must be implemented (see list below). Every active modifier visible as a persistent HUD/map indicator (never hidden).
8. **Magnetic Storm** (concrete effect): increases corrective circle width (reduces `LegTurnRate` and `CorrectiveStrength`), reduces `JumpJetLateralThrust` and `JumpJetAirControlStrength`. Does NOT disable Jump Jets or independent torso.
9. Auto-save on each node completion (not mid-fight). Single save slot. Resume at next zone/sector choice.
10. Run-end: player death (fail) or final node cleared (success) → sector jump available.
11. Node-to-node transition: fade, camera reset, respawn at entry connector.

**Launch Sector Modifier list (10):**

| Modifier | Polarity | Effect |
|---|---|---|
| Salvage Windfall | Positive | +Salvage drop rate, rest of sector |
| Relay Recovered | Positive | Alert Level ramp slows, rest of sector |
| Repair Cache Secured | Positive | Passive HP/armor regen, rest of sector |
| Local Air Superiority | Positive | Ranged Attacker spawn weight reduced |
| Overdrive Surplus | Positive | Reduced Overdrive cooldown or increased duration |
| Contested Airspace | Negative | Enemy reinforcement count increased |
| Magnetic Storm | Negative | Widens corrective circles, reduces Jump Jet lateral authority |
| Heightened Aggression | Negative | Enemy fire-rate/aggression raised |
| Salvage Blackout | Negative | Reduced Salvage drop rate |
| Heat Interference | Negative | Increased heat generation per shot |

**Do not:**
- Change Phase 0 movement rules
- Implement Salvage economy or Phase 3 Overdrive yet

**Human checkpoint:**
- Full Phase 0 suite still feels good under rising Alert Level and modifiers
- Magnetic Storm pressures the feel without breaking the mech
- Node choices feel meaningful

**Acceptance criteria:**
- *Agent-verifiable:* Node graph works, Alert Level increments correctly (count scaling), sector baseline applies (stat scaling), Magnetic Storm affects `LegTurnRate`/`CorrectiveStrength`/`JumpJetLateralThrust`, modifiers apply and clear on sector-jump, auto-save writes on node completion and resumes at next choice

---

## 6. Phase 3 — Salvage, Overdrive & Run Economy

**Goal:** Turn the game into a roguelite (risk, reward, build-as-you-go).

**Context for the agent:**
Movement, heat, and chassis systems from Phase 0–1 stay active. This phase only adds economy and expands Overdrive.

**Agent tasks:**
1. Dual currency: `Salvage` (in-run, resets) and `Requisition` (meta, persists). Never combined.
2. `SalvageItemData : ScriptableObject` + drop tables keyed per enemy/node type.
3. Weight-class Overdrive identities — replace Phase 0 generic multipliers. Read `WeightClass` from `ChassisData`:

   | Weight Class | Focus | Primary Effects |
   |---|---|---|
   | Heavy (Anvil, Warden) | Armor / Momentum | Increased damage resistance, stronger momentum retention |
   | Medium (Driftwork) | Weapons | Increased fire rate or damage, improved heat or lock-on |
   | Light (Sparrow, Harrier) | Speed / Agility | Higher max speed, tighter corrective circles, stronger Jump Jet lateral |

4. Passive tier system (full list in Quick Reference above):
   - **Common:** flat economy tweaks (heat capacity, ammo capacity, regen, Salvage drop rate). Always stack additively.
   - **Uncommon:** 10 named passives (flags or magnitude multipliers on existing systems). See Quick Reference for full list.
   - **Rare:** 6 named passives (one per launch weapon), auto-fire from unused hardpoint, shares heat/ammo economy. Capped by `ChassisData.HardpointCount`.
5. Sector-by-sector rarity curve:

   | Sector | Common | Uncommon | Rare |
   |---|---|---|---|
   | 1 | 50% | 40% | 10% |
   | 2 | 42% | 41% | 17% |
   | 3 | 35% | 42% | 23% |
   | 4 | 27% | 44% | 29% |
   | 5 | 20% | 45% | 35% |

6. Duplicate resolution:
   - Common: stack additively.
   - Uncommon magnitude: stack with diminishing returns to a cap.
   - Uncommon flag: already on — convert duplicate to flat Salvage.
   - Rare: (1) duplicate = auto stack bonus on existing copy; (2) new + free hardpoint = equip; (3) new + full hardpoints = replace-decision UI (swap or decline → Salvage); (4) no hardpoints and no existing Rares = re-sample Common/Uncommon.
7. Mid-run choice UI: 2–3 options at defined choice nodes, drawn from rarity curve.
8. Persist loadout state (heat, ammo, HP, Salvage, Overdrive, equipped Rares) across node transitions.
9. **No secondary resource pool.** Heat is the only weapon gate.
10. Death payout: `Requisition` proportional to sectors/nodes explored, never zero on failure.
11. Elite/Siege nodes: flagged on map before entry, above-baseline Salvage + Requisition reward.
12. Hazard telegraphing: every hazard node shows a tell before dealing damage — no blind punishment.

**Do not:**
- Add a second resource that gates Overdrive or Jump Jets
- Change locked movement models

**Human checkpoint:**
- Weight-class Overdrive feels distinct per chassis
- Two runs with same chassis feel different from finds
- Failed runs still feel productive
- Heavy chassis carrying more Rares than light feels like a real tradeoff

**Acceptance criteria:**
- *Agent-verifiable:* Currencies track independently, weight-class Overdrive applies correct effects per `WeightClass` enum, Rare hardpoint cap enforced from `ChassisData.HardpointCount`, all duplicate rules trigger correctly, rarity rolls match sector table, death payout never zero, no secondary resource pool exists
- *Human-only:* Economy produces felt build variety, weight-class Overdrive feels like a distinct mode

---

## 7. Phase 4 — Hub / Carrier & Meta-Progression

**Goal:** Make the player want to start another run.

**Context for the agent:**
The chassis selected here is a `ChassisData` asset that brings the full Phase 0 movement profile, `HardpointCount`, and weight-class Overdrive identity into the run.

**Agent tasks:**
1. Hub/carrier space (minimal diegetic dressing OK).
2. Chassis selection: loads and applies the full `ChassisData` asset via `ApplyChassisData` (movement values, `HardpointCount`, `WeightClass`). Must surface weight class and Overdrive identity clearly before the player commits.
3. Starting weapon selection (light customization, assigned to available hardpoints).
4. `Requisition` spend on unlocks.
5. Faction Reputation tracking per faction — persists regardless of run outcome. Feeds Chimera unlock (max both factions, across multiple playthroughs) and Broker's War mystery beats.
6. Carrier evolution: unlock flags/tiers on save data. Not a new progression system.
7. Opt-in difficulty dial: toggle screen + payout multiplier hook only. Modifier list is Phase 8.
8. **Hub-side save timing:** write `Requisition`, Faction Reputation, unlocks, Chimera progress to disk immediately on every change — not batched. Verify via forced-kill test after a purchase.

**Do not:**
- Allow mid-run chassis or loadout swapping
- Build deep skill trees yet

**Human checkpoint:**
- Chassis select clearly communicates weight class and Overdrive identity
- Losing a run still feels like progress

**Acceptance criteria:**
- *Agent-verifiable:* Chassis selection applies correct `ChassisData` (movement + hardpoints + WeightClass), starting weapons equip, Requisition and Reputation persist and award correctly, hub state writes on change (crash-test verified)
- *Human-only:* Unlock loop feels motivating

---

## 8. Phase 5 — Enemy, Chassis & Sector Variety

**Goal:** Stop the loop from feeling repetitive.

**Context for the agent:**
All enemies continue to use simplified movement only (Section 1.7). Player chassis continue to use the full Phase 0 suite + `ChassisData` assets.

**Agent tasks:**
1. Three launch archetypes (all use simplified movement — acceleration + turn rate only):
   - **Rusher:** `Approach` state only, no self-preservation. Swarm unit. Low HP. Punishes no area-coverage weapon.
   - **Ranged Attacker:** New `HoldRange` state (backs away to maintain max range rather than circling). Uses Lance-type weapon. Punishes no gap-closer.
   - **Attention Grabber:** Larger silhouette (Compact-lineage scale). AoE attacks. Soft priority target in mixed encounters. Not a full elite.
2. Bring real weapon roster online (Chainsaw, Widowmaker, Needler, Lance, Buzzsaw, Hailstorm) replacing abstract Phase 1 prototypes. All weapons remain torso-driven.
3. `FactionCommanderController : EnemyMechController` — extends the enemy controller, fixed hand-authored loadout:
   - **Sector 2 Compact Commander:** armor check — high EHP, sustained DPS, minimal mobility. Punishes no anti-tank answer.
   - **Sector 4 Dominion Commander:** mobility check — evasive, high mobility. Punishes no lock-on or burst tool.
   - Both scale only via sector-baseline multiplier. Standard Salvage/Requisition reward.
4. Final boss: power-matched Rival system — see subsection below.
5. First-run fixed Rival + `hasMetRivalFirstTime` bool flag + Weapon Unlock Token on rare first win.

**Do not:**
- Give enemies corrective circle / independent torso / jump jets
- Create a parallel chassis system — use `ChassisData` assets throughout

**Human checkpoint:**
- Each archetype demands a different response
- Attention Grabber silhouette draws the eye in mixed encounters
- Commanders expose build gaps fairly without being walls
- Rival feels like a foil, not a mirror or hard counter

**Acceptance criteria:**
- *Agent-verifiable:* All archetypes use only simplified movement, `HoldRange` maintains distance correctly, real weapons fire from torso, Rival Power Rating snapshots on zone entry, `hasMetRivalFirstTime` gates fixed vs adaptive correctly, Weapon Unlock Token awards once only
- *Human-only:* Parameter differences translate to felt differences, Rival feels like a skilled opponent

---

### Rival System (Final Boss — Power-Matched, Build-Adaptive)

1. **Per-axis rolling tracker** (last 3–5 encounters, not lifetime): build-shape axes (DPS, effective HP, regen, mobility) + universal stats (max health, top speed, jump fuel uptime).
2. **Normalize → Power Rating.** Weighting is a playtest task — flag it, don't derive it on paper.
3. **Snapshot on zone entry.** Never adjust mid-fight.
4. **Clamp to a hand-set floor/ceiling** regardless of run extremes.
5. **Dominant-stat flag selects a foil archetype:**

   | Dominant stat | Boss archetype |
   |---|---|
   | DPS | Tank-foil |
   | EHP / regen | Burst-foil |
   | Mobility | Attrition-foil |
   | Balanced | Balanced |

6. Build the archetype to the snapshotted Power Rating using the same enemy/weapon systems.

**First appearance (tutorial run):** Fixed hand-authored loadout (Phase-5-level difficulty). Skips the adaptive pipeline — `hasMetRivalFirstTime = false`. Bottom-center on-screen text: "WARNING: Custom mech detected — beyond standard hostile specifications." Rare win: Weapon Unlock Token (one-time only). Post-first-encounter: "Rival Preview" practice fight accessible from hub, reduced reward, not farmable.

---

## 9. Phase 6 — UI / UX, Feedback & Style

**Goal:** Make the loop legible and sell weight/impact.

**Agent tasks:**
1. Full UI flow: `Hub → Chassis Select → Sector Map → [Node (modal overlay) → ... → Sector-End Boss] → Sector Complete → Hub`. Sector loop ×5. Faction Commander fights end Sectors 2 and 4; Rival ends Sector 5.
2. **Dual-input menus from the start:** build explicit navigation paths for both mouse+keyboard and gamepad on every UI screen. Use Unity's Navigation system on `Selectable` components. Do not build mouse-only and retrofit.
3. Chassis Select must surface: weight class, Overdrive identity, `HardpointCount`.
4. **HUD (UI Toolkit or uGUI):** heat meter, ammo per weapon, lock-on reticle state, health/armor, **jump fuel**, **Overdrive state/cooldown**.
5. Contextual one-time prompts (non-blocking): first enemy → move/aim/fire; first missile lock → fire secondary; first low jump fuel; first Overdrive available. One-time bool per save profile. Fades after a few seconds or on relevant input.
6. Pause-menu control reference: static screen showing current bindings for both input schemes, reflects active input device.
7. Hit/destruction feedback: screen shake (0.15 intensity, 0.2 s starting value) + hit-sound + VFX burst. Heavier chassis = more pronounced shake. Weight-class Overdrive activation should have distinct visual + audio feedback per class.
8. **Locked back/exit rules:** freely return from Chassis Select to Hub before Launch; after Launch only "Quit to Hub" via pause menu (forfeits progress since last auto-save — state this in the quit confirmation prompt).
9. HUD hides combat elements during event-node dialogue and hub screens; reappears on combat node entry.
10. Dynamic music: (1) Sector Control Value crossfade (Compact/Dominion stems); (2) three-tier intensity layer (Explore/Combat/Critical at sub-25% HP). Overdrive intensifies current tier rather than adding a fourth. Stingers at key beats (Rival warning, Commander defeat, sector complete, Rival win/loss). Passive pickups stay silent.

**Do not:**
- Build new gameplay systems
- Allow mid-run loadout screen

**Human checkpoint:**
- Full HUD readable at a glance (heat, ammo, jump fuel, Overdrive all visible)
- Chassis Select clearly communicates weight class and Overdrive identity before commit
- Feedback sells weight class visually and audibly
- Contextual prompts teach without requiring the pause-menu reference in the first minutes

**Acceptance criteria:**
- *Agent-verifiable:* Full Hub-to-Hub flow with no dead ends, modal overlays pause scene without unloading, all HUD elements update from state, contextual prompts fire once per save profile, dual-input navigation works on all screens, back/exit rules enforced, crash-test hub save confirmed
- *Human-only:* At-a-glance readability, feedback feels impactful, UI makes loop legible without explanation

---

## 10. Phase 7 — Vertical Slice

**Goal:** The "show this to someone" build.

**Vertical-slice scope (locked):** One complete, replayable **sector** + the full hub loop. Not required: all five sectors content-complete, both Commanders polished, or adaptive Rival fully tuned.

**Must-be-present checklist:**
- Hub → Chassis Select → Sector Map → Node(s) → Sector Complete / Run End → Hub
- At least one chassis from each weight class selectable
- Real weapon roster functional
- Corrective circle, Independent Torso, Jump Jets, and weight-class Overdrive all readable in combat
- At least one combat node and one event/choice node
- Salvage drops + mid-run upgrade choice
- Full HUD (heat, ammo, jump fuel, Overdrive, lock-on)
- Death awards Requisition and returns to Hub
- Basic hit/destruction feedback present

Greybox geometry and simple VFX are acceptable provided loop and feel are legible.

**Agent tasks:**
- Integrate all systems into the end-to-end flow above
- Replace only placeholders that block comprehension; flag remaining art/audio for a human pass
- Full audio pass: weapon SFX (per Audio Direction — see companion GDD), mech servos/movement, dynamic music tiers, hit/destruction
- Performance pass targeting 60 fps on a mid-range PC

**Human checkpoint (non-delegable):**
Cold playtest with zero explanation — player understands loop, feels the intended weight/agility blend, wants another run.

**Acceptance criteria:**
- *Agent-verifiable:* Full Hub → sector → Hub without crashes, must-be-present checklist items functional, ~60 fps on target hardware
- *Human-only:* First-time player understands and enjoys the loop unaided, combat feel matches Sim-Weight / Agile-Action / Arcade-Energy blend

---

## 11. Phase 8 — Content Scaling & Endgame (Optional)

Phase 7 is the real finish line. Everything here is additive — no new core systems.

**Suggested priority if time-limited:**
1. Opt-in difficulty modifiers (starter list: harsher Alert scaling, reduced Salvage drop rates, tighter heat economy, lower starting ammo/fuel, more frequent elite nodes, no mid-run repair)
2. Additional sector themes / node variants
3. New enemy archetypes filling triangle gaps
4. Reputation-gated unlocks (Compact-themed heavy variant, Dominion-themed light variant, Chimera at max both)
5. Deeper meta-progression, challenge modes, New Game+, seeded runs
6. Post-launch: Mystery roll table (Vault Beneath, Ghost Command, Long Game added to Broker's War)
7. Out-of-scope for v1: co-op mode (new core system — dream item only)

All new chassis/weapon additions must follow the **no-power-creep rule**: different primary stat, reaches power level through a different combination of stats, can lose to a launch-roster entry in some scenario.

---

## 12. Design Decision Log (Agent-Visible)

- Movement: Corrective circle on legs, Pure Aim-Driven camera, Full Independent Torso, Jump Jets with spool-up/spool-down/fight-gravity/gravity-braking ceiling/air-control/feet-align-to-aim. [2026-08-16, spool-down and ceiling curve 2026-10-20]
- MomentumRetention is a rate-limited bleed toward a floor, not a lateral-decay exponent. MomentumBleedRate is the rate limit. [2026-10-20]
- Camera Phase 0 is custom AimCameraRig, not Cinemachine. Parameters locked. [2026-10-20]
- Grounded is capsule support, not a single centre ray. Missed ray is “no ground,” not a height to subtract. Ceiling backstop must not teleport. [2026-10-20]
- Fuel refills only while grounded. Chassis swap does not grant fuel. [2026-10-20]
- `ChassisData : ScriptableObject` holds all movement/torso/jump-jet tunables; runtime swap (`ApplyChassisData()`) required. Fields are PascalCase. Linear fields are centimetres; ToTuning() × 0.01. [2026-08-16, unit and naming 2026-10-20]
- Input is a single "Mech" InputActionMap with two control schemes, not two maps. [2026-10-20]
- Overdrive Phase 0 stand-in: button, 3.2s/9s, generic multipliers. Visual required; audio deferred. [2026-08-16]
- Overdrive Phase 3: weight-class identity (Heavy=Armor/Momentum, Medium=Weapons, Light=Speed/Agility). No secondary resource pool. [2026-08-16]
- Enemies: simplified movement only — no corrective circle, torso, jets, or Overdrive. [2026-08-16]
- Phase 6 back/exit rules locked. HUD includes jump fuel + Overdrive. Chassis Select surfaces weight class + Overdrive identity. [2026-08-16]
- Vertical slice scope = one sector + hub loop. [2026-08-16]
- Engine migrated from UE5 to Unity 6.6+. [2026-10-20]
- Cinder Expanse: name locked (no longer placeholder). [2026-10-20]

---

## 13. How to Hand a Phase to an Agent

```
Read Phase [X] from Cinder_Concern_GDD_Agent_Unity.md.

Implement ONLY the Agent tasks listed.
Obey every LOCKED system in Section 1.
Obey the Do not list.
Engine is Unity 6.6+. All class names are C#/Unity conventions.
Chassis asset linear fields are centimetres; ToTuning() converts by 0.01.
Do not mark Human checkpoints complete.
When finished, summarize created/changed assets and list values that still need human tuning.
```
