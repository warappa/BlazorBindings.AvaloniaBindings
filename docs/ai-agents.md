# AI coding agents

This repository is set up for AI coding agents using **open, vendor-neutral standards only**:

| File / folder | Standard | Purpose |
|---|---|---|
| [`AGENTS.md`](../AGENTS.md) | [agents.md](https://agents.md) | Always-loaded project instructions (layout, commands, rules) |
| [`.agents/skills/<name>/SKILL.md`](../.agents/skills/) | [Agent Skills](https://agentskills.io/specification) | On-demand workflows, loaded when a task matches their `description` |
| `.claude/skills` → `../.agents/skills` | *(symlink, compatibility only)* | For tools that don't scan `.agents/skills` yet |

There are deliberately **no** tool-specific instruction files (`CLAUDE.md`, `.clinerules`, `opencode.json`, `.omp/`, `.dsh/`, …).
Edit `AGENTS.md` and `.agents/skills/`. Every tool reads them.

## Tool support

Checked against each tool's documentation on 2026-12-11:

| Tool | `AGENTS.md` | Nested `AGENTS.md` | Skills found via |
|---|---|---|---|
| [OpenCode](https://opencode.ai/docs/rules) | yes | yes (lazy) | `.agents/skills` |
| [omp (Oh My Pi)](https://github.com/can1357/oh-my-pi) | yes | yes | `.agents/skills` |
| [DeepSeek Harness](https://github.com/deepseek-ai/deepseek-harness) | yes | yes (on file access) | `.agents/skills` (default `dsh-base` bundle) |
| [Cline](https://docs.cline.bot/customization/skills) | yes | not documented | `.claude/skills` symlink (Cline doesn't scan `.agents/skills`) |
| [Claude Code](https://code.claude.com/docs/en/memory) ≥ 2.1.277 | yes, as long as **no `CLAUDE.md`** exists | on demand | `.claude/skills` symlink |

OpenCode and omp scan both `.agents/skills` and `.claude/skills`. omp (v19.4) is verified to list each skill
only once despite the symlink.

### Why no `CLAUDE.md`?

Claude Code reads `AGENTS.md` only if there is no `CLAUDE.md`. Adding one, even as a pointer, would make
Claude Code ignore `AGENTS.md` and create a second source of truth. Personal Claude-only notes belong in
`~/.claude/CLAUDE.md` or the user's own memory, not in this repo.

### The `.claude/skills` symlink

`.claude/skills` is a relative symlink to `../.agents/skills`. It is the **only** vendor-specific path, and it
serves **both Claude Code and Cline**. Don't delete it, and don't put skills directly into `.claude/skills`.

**Windows:** git checks symlinks out as plain text files unless symlinks are enabled:

```powershell
# once, with Developer Mode enabled (or as admin)
git config --global core.symlinks true
# then re-checkout the link
git checkout -- .claude/skills
```

Without it, everything still works, except that Claude Code and Cline won't see the skills (`AGENTS.md` is unaffected).

## Adding or changing a skill

1. Create `.agents/skills/<skill-name>/SKILL.md`. Nothing else is needed, because the symlink exposes it automatically.
2. Frontmatter (spec-compliant fields only, so every tool accepts it):

   ```yaml
   ---
   name: skill-name            # must equal the folder name; lowercase a-z, 0-9, single hyphens; max 64 chars
   description: What it does and when to use it (max 1024 chars). Agents decide by this text alone.
   license: MIT                # optional
   ---
   ```

   Avoid tool-specific keys (`allowed-tools`, `disable-model-invocation`, `model`, …).
3. Keep `SKILL.md` under ~500 lines. Move long material to `references/`, `scripts/` or `assets/` inside the skill
   folder and link to it relatively.
4. Add the skill to the list at the end of `AGENTS.md`.
5. Write steps that agents can verify (commands, expected output) and check them against the real repo.

## Portable skills for library users

[`docs/skills/`](skills/) holds skills meant for **other** repositories (apps that use this library), e.g.
`generate-avalonia-blazor-wrappers`. They are deliberately outside `.agents/skills/` so agents working on this
repository don't load them. Users copy the folder into their own `.agents/skills/` (or `.claude/skills/`).

## Changing `AGENTS.md`

- Keep it short and limited to what every session needs. Move procedures into skills.
- A subfolder can get its own `AGENTS.md` for local rules. Most tools load the nearest one when working there
  (see `src/BlazorBindings.AvaloniaBindings.ComponentGenerator/AGENTS.md`).
