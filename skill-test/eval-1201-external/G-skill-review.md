# G — skill-reviewer review: `skills/apc-field-ui` (full lens, 2026-12-01)

Reviewed: `SKILL.md` (217 lines), `references/{dialog,setup,assets,troubleshooting}.md`. Shape: single skill + 4 on-demand references. Checked against `tools/install-skill.sh` (path substitution) and `src/APC.UI.Demo/Templates/` (template names exist).

## TL;DR

A procedure-heavy build skill whose mechanics are strong: one verify command, a control-selection table with a "do not build it, tell the user" exit, and a question format that turns every self-made decision into a yes/B answer. Its weakness is the opposite of a typical skill: it is dense with case rules accreted from past demos (row counts like "Bin top 5", "Hard Bin 8 beside Soft Bin 5", `Math.Min(Px(64), …)`), while the *goal* those rules serve — what an operator must grasp at a glance, under what conditions — is not written anywhere in the skill. The demo prompts supplied that goal ("3초 안에 알아야 할 것", "스캔 + Primary 하나") so demo scores measured skill + prompt, not the skill alone. A real request without that preamble gets only the rules.

**Weakness clusters:**
1. Rules without the goal — operator-facing UX intent lives in the eval prompts, not in the skill.
2. Overfit accretion — case-specific patches tuned to past demo prompts, hard to generalize, and untested on unseen requests.

## Strengths to keep

- 🟣 **One command owns build + render + checks** (`SKILL.md:191-194`) — `verify.sh` with class names only, rerun "until `== 완료`"; the agent never assembles a build/render pipeline itself. *Generalizes:* give every build skill one verify entry point whose output has a fixed success line.
- 🟣 **Element → control table with an explicit missing-element exit** (`SKILL.md:79-103`) — "If an element is missing from the table, do not build it — tell the user" stops silent custom controls. *Generalizes:* a closed vocabulary plus "escalate, don't invent".
- 🟣 **Questions shaped as "A로 했습니다. B로 할까요?"** (`SKILL.md:197-207`) — grouped, capped at 8, ordered by impact, top 4 asked via tool when possible; every self-made decision becomes answerable with "yes" or "B".
- 🟣 **api.md is the single API source** (`SKILL.md:40`) — the skill decides *what* to use, the generated doc owns *how*; avoids API drift in prose. Also "Do not read control sources" bounds context.
- 🟣 **Blocked-state samples** (`references/dialog.md:71-72`) — prerequisites come from data, and the sample dialog starts blocked so the PNG proves the block and its reason. Turns a behavioral rule into something a static render can show.
- 🟣 **Failure-derived guard with cause** (`SKILL.md:9`) — heredoc ban states the failure (Korean text breaks quoting) and the recovery (rewrite every file with Write).
- 🟣 **Conditional reference loading** (`SKILL.md:15-19`) — each reference names the situation that triggers reading it; base context stays at one file.
- 🟣 **Description has scope in both directions** (`SKILL.md:3`) — Korean domain keywords for triggering plus "Not for WPF, web, or .NET 6/8".

## Findings

### 🟡 1. Operator goal is absent; demo prompts supplied it instead

**Why:** the "3 seconds / biggest and topmost / scan + one Primary / blocked with written reason" criteria appear in every demo `PROMPT.md` (e.g. `skill-test/demo-1201-effort/high/C1-plating/PROMPT.md:8-11`) but not in the skill (no "glance", "3초", or operator-task statement in `SKILL.md`), so demo scores overstate what a bare request gets.

**Fix:** add a 5–8 line "What the screen is for" section at the top of §4 (who uses it, distance/input devices, the one thing to grasp at a glance, the one action) and run at least one demo without the UX preamble to measure the gap.

*`SKILL.md:42-45` · Small · ✅ quick win*

### 🟡 2. Case-specific rules accreted from past demo prompts

**Why:** rules name past demo contents ("5–6 materials, 5 floors, Bin top 5" `:66`, "Hard Bin 8 beside Soft Bin 5" `:68`, "12 cart slots" `:67`, "no `Math.Min(Px(64), …)` caps, no hand-picked `W * .46`" `:105`), which reads as patching observed agent mistakes; an unseen screen shape gets no principle, only neighbors' patches, and each new patch adds tokens to every run.

**Fix:** for each §4a/§4-1 bullet, state the principle in one line and move the concrete case to a short "examples" reference; then test on requests written by someone other than the skill author (held-out set) before adding more rules.

*`SKILL.md:62-70`, `SKILL.md:104-108` · Large*

### 🟡 3. Hierarchy rules are self-verified by the author agent

**Why:** §4-1 "Screen hierarchy" says render cannot check it (`:136`) and the done check asks the same agent to answer yes/no on its own PNG (`:178-186`); the demos then had Opus grade it with an Opus-written rubric — no independent check anywhere in the loop.

**Fix:** keep the self-check, but add an external review step to the evaluation process (blind reviewer from another model family or a person; see `skill-test/eval-1201-external/`), not to the skill itself.

*`SKILL.md:136`, `SKILL.md:176-189` · Medium*

### 🟢 4. Status-color rules spread across five places

**Why:** `StatusKind` meaning is defined at `:89`, `:111`, `:145`, `:153-159`, `:214`; an edit to one (e.g. Warn = "current step") can drift from the others.

**Fix:** keep the mapping in `:153-159` only and replace the others with a pointer ("colors: §Status colors").

*`SKILL.md:89`, `:111`, `:145`, `:214` · Small · ✅ quick win*

### 🟢 5. No display/ergonomic baseline for size decisions

**Why:** the skill fixes font "as is" (`:132`) and many heights in `S(px)`, but never states the assumed monitor, viewing distance or minimum readable size, so an agent cannot reason about a 1366×768 panel PC or a wall display.

**Fix:** state the baseline (e.g. 1920×1080, ~60 cm, mouse/pen per user decision) in the new goal section from finding 1.

*`SKILL.md:44`, `:132` · Small · ✅ quick win*

### ⚪ 6. "Final report in Korean" stated twice

**Why:** `:13` and `:196` both say it; harmless but part of the same duplication pattern.

**Fix:** drop the one at `:196`.

*`SKILL.md:196` · Small · ✅ quick win*

## Patterns across findings

- The skill grew by fixing what demos exposed; every demo used the same prompt preamble and the same author-written rubric, so the rules converge on that loop (findings 1–3).
- Mechanics (tools, verification, question format) are generic and transferable; the layout rules are the overfit part.

## Next step

Fix 1 and 5 (one short section), then run one held-out request without the UX preamble to see how much the preamble was carrying.

Severity: 🔴 critical · 🟡 high · 🟢 medium · ⚪ low · 🟣 strength
