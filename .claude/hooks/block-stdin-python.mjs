// PreToolUse(Bash): block python that reads its script from stdin (`python -`, `python3 -X utf8 -`, `py -`).
// On this Windows/Git Bash setup the WindowsApps python3 stub never sees EOF, even with a heredoc or </dev/null,
// so the command hangs, gets moved to the background and later runs the rest of its line (2026-12-02: 5 hangs,
// one late `sed` that duplicated a source line). Writing a script file and running it always works.
import { readFileSync } from "node:fs";

const PY = /(^|[\\/])(python3?|py)(\.exe)?$/i;

export function readsStdinScript(command) {
  for (const segment of command.split(/\r?\n|&&|\|\||[;|&]/)) {
    const tokens = segment.trim().split(/\s+/).filter(Boolean);
    while (tokens.length && /^\w+=/.test(tokens[0])) tokens.shift(); // VAR=x python -
    if (!tokens.length || !PY.test(tokens[0].replace(/^["']|["']$/g, ""))) continue;
    if (tokens.slice(1).some(t => t === "-" || /^-<</.test(t) || /^-</.test(t))) return true;
  }
  return false;
}

if (process.argv[2] === "--self-test") {
  const block = ["python -", "python3 -X utf8 - <<'EOF'", "cd x && python -X utf8 - 2>/dev/null </dev/null; sed -i s/a/b/ f",
    "py -", "/c/x/python.exe -I -", "echo 1 | python3 -", "PYTHONIOENCODING=utf8 python -"];
  const pass = ["python -X utf8 tools/demo-tokens.py", "python3 script.py --flag", "ls -", "git diff -- a.cs",
    "echo python - is bad", "python -c \"print(1)\"", "node -e 1"];
  const bad = [...block.filter(c => !readsStdinScript(c)), ...pass.filter(c => readsStdinScript(c))];
  if (bad.length) { console.error("self-test failed:", bad); process.exit(1); }
  console.log("self-test ok"); process.exit(0);
}

let input = "";
try { input = readFileSync(0, "utf8"); } catch { process.exit(0); }
let command = "";
try { command = JSON.parse(input).tool_input?.command ?? ""; } catch { process.exit(0); }
if (readsStdinScript(command)) {
  console.error("Blocked: python reading its script from stdin (`python -`, `python3 -`, heredoc into python) hangs on this machine " +
    "and later runs the rest of the command line in the background. Write the script to a .py file (Write tool) and run `python -X utf8 <file.py>`.");
  process.exit(2);
}
