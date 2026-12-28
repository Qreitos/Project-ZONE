# AGENTS.md — Approved project working agreements

This repository is for an original PC 3D hardcore PvPvE survival extraction FPS set in fictional post-apocalyptic Slovak locations. The owner approved these working agreements on 17 December 2026 and the AI-003 workflow on 21 December 2026. Verify repository setup and tool availability before using the proposed paths and commands. Do not copy proprietary game assets or designs.

## Sources of truth

- Read the applicable AGENTS.md files, README.md, the relevant sections of docs/GDD.md and docs/TDD.md, and the assigned issue before editing.
- GDD defines the game; TDD defines the approved technical decisions. Proposed or open decisions are not requirements. Report contradictions rather than silently changing the design.
- Planned locations: game/ (Unity), backend/ (Quarkus), contracts/ (versioned item JSON and API schemas), infrastructure/ (Compose and deployment), docs/ (GDD, TDD, roadmap and ADRs). Verify actual paths. Missing files/tools are blockers, not permission to invent their content.
- Code identifiers, contracts, test names and commits in English; communicate and maintain design documentation in Slovak unless requested otherwise. Use docs/ROADMAP.md for milestone dependencies; issue requirements govern the current task. Roadmap IDs are not necessarily existing GitHub issues.

## Approved technical constraints

- Unity 6.7 LTS, URP; modular GameObjects and pure C#, manual dependency injection, uGUI, one MVP map scene. Respect assembly boundaries and existing patterns.
- Follow [ADR-0002](docs/adr/ADR-0002-photon-fusion-and-voice.md). Photon Fusion 2 uses GameMode.Server on our authoritative Linux dedicated server and GameMode.Client for players. Run at 30 Hz and later test 60 Hz. CharacterController plus C# motor, prediction, reconciliation, 2-tick initial interpolation, max 150 ms lag compensation, distance/zone relevance, server projectile simulation and pooled client effects.
- Only official servers. No player-hosted servers. Server controls movement validity, combat, NPCs, loot, health, extraction, item use and voice authorization; client input is untrusted. Do not send sensitive server-only data to clients.
- Quarkus 3.40 LTS, Java 25 LTS, PostgreSQL, modular monolith, rootless Podman and podman-compose locally. Keep Docker Compose and OCI compatibility. Limit Ryuk overrides to the local rootless test process. Use Maven Wrapper and Flyway where established. One profile per account in MVP.
- Steam Authentication from the start; OAuth2 Client Credentials for game servers, one-use join/reconnect tickets, separate public/internal/admin interfaces. Server-only anti-cheat; no externally integrated client anti-cheat or kernel driver. Secure transport before public playtests; do not design custom cryptography.
- ItemDefinition separated from UUID ItemInstance; versioned shared JSON catalog, relational model plus typed JSONB, hierarchical containers, transactional reservations, idempotent settlement, audit and checkpoints. Never allow duplicate ownership. Never accept client-controlled prices, damage or currency.
- Photon Voice 2 with Opus, separate local/radio PTT, 25 m local voice, dynamic radio range, battery, interference, AI infection and authorization by server state; local speech/NPC noise also during radio use. No recording voice in MVP. Verify actual delivery before client filtering, including revocation on reconnect. Room membership, client subscriptions and mute controls do not establish authorization.
- The owner approved the Photon stack. Production integration still requires SDK compatibility evidence and approval of the pinned dependencies. Distinguish Single, test adapters and live Server sessions in evidence. Track unresolved criteria in [NET-000](docs/engineering/NET-000.md).
- Performance targets (not yet verified): Fedora notebook 720p/30 FPS and Windows desktop 1080p/60 FPS. Profile before optimizing.

## Work on one issue at a time

1. Inspect git status and relevant files, user edits, test tooling and acceptance criteria. For consequential architecture/contract/schema changes or unclear requirements, propose a plan and obtain approval first.
2. Create a short feature/fix branch for the assigned change. Never implement directly on main. Preserve unrelated work. If concurrent work is needed, use separate authorized branches/worktrees and avoid overlapping changes.
3. Make the smallest coherent changes that satisfy the task. Reuse existing patterns; no speculative frameworks, unrelated formatting or surprise dependency upgrades. Ask before adding production dependencies or changing approved architecture, public contracts, major schema assumptions, or scope.
4. Write tests alongside code; for regressions reproduce the defect first where practical. Do not weaken tests to make failures disappear. Update contract fixtures on both sides when needed.
5. Run relevant checks and inspect the diff. Report changed files, commands actually executed and observed results, unrun checks with reasons, assumptions and remaining risks. Never report unrun tests as passed.
6. Follow the AI-003 permissions below. Stop at the assigned issue and report the result, including the PR link or any blocker.

### AI-003 task permissions

- For an assigned implementation task, proceed without repeated confirmation through project file inspection and edits, checkpoints, implementation, subagent delegation, tests, builds, review and fixes. Respect narrower instructions such as read-only requests.
- The coordinator may create the task branch and worktree, stage only reviewed task changes, inspect the staged diff, commit, push that feature/fix branch to the verified Project ZONE origin and open a PR against main in this repository. No separate owner prompt is needed for these steps. Check the full branch diff before publishing. Preserve unrelated work, including pre-existing staged changes.
- The owner reviews the PR and explicitly approves every merge, including merges into main. Do not enable auto-merge. Keep existing approval requirements for scope, architecture, contracts, schema and production dependencies. Ask before destructive operations, paid services, releases, deployments and other external operations outside the approved task permissions.
- These permissions do not override the sandbox, managed policies or verification requirements. If a command is denied, use a permitted alternative or report the blocker.

### Delegation, review and recovery

#### AI-004 efficient workflow

- **Implementation quality takes priority over token savings.** Use additional context, analysis, tests and independent review whenever needed to ensure correctness, security and maintainability.
- Handle routine fixes, parameter tuning and documentation updates yourself, with no subagents. Inspect the diff and run relevant checks.
- For a new gameplay mechanic, use one `code-reviewer`. Reuse that reviewer for follow-up checks.
- For architecture, networking or security work, delegate only distinct tasks that need specialist input. Use at most three concurrent subagents across the project. Apply this rule to risky changes even when the diff is small. Keep independent review for risky modules.
- For independent review, start in a fresh context with the criteria, diff and tests, without the implementer's verdict. Then compare findings with the attempt history and preserve the original verdict.
- Reuse verified context within the session. Read required sources once, then revisit only changed or uncertain sections. Request short log excerpts, expand them when diagnosing failures and keep progress updates brief.
- Keep all required automated tests, security checks and approval boundaries. Define each delegate's role, allowed paths and expected evidence before starting. Keep one writer per worktree.
- Before a risky change, record the approved baseline and verify recovery in a separate copy.
- Stop after two unsuccessful fixes for the same cause and reassess with the owner. Preserve all existing approval boundaries.

See [AI-001](docs/engineering/AI-001.md) for the workflow, handoff template and limits of the recovery drill.
When delegating, select the [AI-002 role](docs/engineering/AI-002.md) for the task. Use `researcher` for evidence, `developer` for implementation, `tester` for verification, `code-reviewer` for correctness, `security-reviewer` for authorization and data protection, and `architect` for TDD alignment. Keep Git writes, external actions and integration with the coordinator. Report unavailable roles instead of silently substituting another profile.

## Unity

- Pure domain rules should be testable without a scene; networking transports and presentation depend on interfaces where useful. Keep authoritative logic separate from shared simulation and client UI.
- Respect existing .asmdef boundaries; no dependency cycles. Apply tick delta, not render FPS, for server simulation. Do not replicate client-trusted outcomes.
- Preserve asset paths, GUIDs and .meta files; move assets with metadata. Use text serialization and version control settings. Do not rewrite large scene/prefab YAML blindly. Use reproducible Editor tooling when practical; otherwise provide exact manual Inspector/scene steps and verification.
- Do not commit generated Library/, Temp/, Logs/, build output or per-user settings. Use Git LFS for appropriate large binary source assets, not source code/text scenes/meta.
- Pin verified package versions; do not claim Editor or target compatibility without import/build evidence.

## Backend and shared contracts

- Keep features modular. Prefer typed DTOs and domain rules over exposing ORM entities directly. Authenticate and authorize each operation, including object ownership.
- Use real transactions, explicit invariants, idempotency, version checks and safe concurrency; test duplicate/replayed commands and failure cases.
- Never edit a deployed Flyway migration; add a new compatible migration with tests. No production DB in local development or CI.
- The canonical catalog belongs in contracts/. Keep stable IDs, units, schema/protocol versions and shared fixtures compatible. No independently maintained conflicting catalogs.

## Verification

- Approved GitHub Actions + GameCI; backend hosted CI, Unity initially local until license/runner setup is verified. Required tests: Unity EditMode/PlayMode, Java JUnit Jupiter 6 (Quarkus BOM)/Mockito, REST Assured, PostgreSQL Testcontainers, contract/security/multiplayer tests, real-hardware performance checks as applicable.
- Run the commands documented in README or workflows. Discover the installed Unity version path, use the repository Maven wrapper (e.g. from backend/ ./mvnw verify when it exists), and run git diff --check. Do not assume commands exist before bootstrap.
- Target 80% coverage in critical domain modules plus required scenario tests. Test inventory ownership, concurrent/retried settlement, authorization, tick/replay and voice routing. Exact coverage measurement scope is to be defined in CI.
- If hardware, Steam AppID, Unity Editor, Docker, credentials or other dependencies are absent, state what remains unverified. Use isolated synthetic dev/test fixtures, never a production authentication bypass.
- A task is not merge-ready if its required critical verification has failed or remains unrun. Provide manual verification steps when needed.

## Safety and operations

- Work within the authorized project; request narrowly scoped permission when blocked. Do not change sandbox settings, install arbitrary packages, or fetch secrets without authorization.
- Never expose tokens, Steam publisher keys, private certificates, license material, production data or secrets in source, prompts, logs or artifacts. Use runtime secrets and separate dev/test/prod credentials. No destructive/reset/clean/force-push operations without explicit authorization.
- No production deployments or Steam set-live without explicit owner approval, tested artifacts and a migration/rollback plan. Only official dedicated server artifacts may be deployed internally.
- Do not modify tests, requirements, CI gates or security checks to hide a failure. Do not add a debug login or cheat/test harness to release builds.
- Keep documentation current; if changing an approved architectural decision, propose an ADR recording context, options, decision and consequences, and update TDD after owner approval.
