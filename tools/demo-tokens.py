"""Where do skill-demo subagents spend tokens?

    python -X utf8 tools/demo-tokens.py [<claude-projects-dir>] [<demo-filter-regex>]

Reads Claude Code subagent transcripts (<projects-dir>/*/subagents/agent-*.jsonl) whose first
prompt names skill-test/.../PROMPT.md. Per API call, context = input + cache_read + cache_creation.
Growth between two calls is split over the tool results/outputs of that turn (by size), then
weighted by how many later calls re-read it, giving "processed input" per cause.
Default projects dir: ~/.claude/projects/C--00P-apc-field-ui.
"""
import json, sys, os, re, glob, collections

IMG_CHARS = 6000   # ponytail: rough char-equivalent of one image, only used to split a shared delta
MIN_CALLS = 8      # shorter runs are stage-2 follow-ups, not whole demos


def category(tool, inp):
    s = json.dumps(inp, ensure_ascii=False).replace('\\', '/')
    if tool == 'Skill': return 'skill load (SKILL.md)'
    if tool == 'Read':
        p = inp.get('file_path', '').replace('\\', '/').lower()
        if p.endswith('.png'): return 'png view'
        if p.endswith(('prompt.md', 'requirements.md')): return 'prompt'
    if 'verify.sh' in s: return 'verify (build+render)'
    if 'new-project.sh' in s: return 'new-project'
    if 'api.md' in s or 'Templates' in s or '/references/' in s: return 'api/template lookup'
    if tool in ('Write', 'Edit'): return 'write/edit code'
    return 'other (own-code reads, misc)'


def size(content):
    if isinstance(content, str): return len(content)
    return sum(IMG_CHARS if x.get('type') == 'image' else len(x.get('text', '')) for x in content or [])


def analyze(path):
    calls, seen, uses, results, prompt = [], {}, {}, collections.defaultdict(list), None
    for line in open(path, encoding='utf-8'):
        d = json.loads(line)
        m = d.get('message') or {}
        c = m.get('content')
        if d.get('type') == 'user' and prompt is None and isinstance(c, str):
            prompt = c
        if d.get('type') == 'assistant' and m.get('usage'):
            u = m['usage']
            ctx = u.get('input_tokens', 0) + u.get('cache_read_input_tokens', 0) + u.get('cache_creation_input_tokens', 0)
            if m.get('id') not in seen:           # streamed chunks repeat the same message id
                seen[m.get('id')] = len(calls)
                calls.append([ctx, 0, []])
            i = seen[m.get('id')]
            calls[i][1] = u.get('output_tokens', 0)
            for x in c or []:
                if x.get('type') == 'tool_use':
                    uses[x['id']] = (category(x['name'], x.get('input', {})), len(json.dumps(x.get('input', {}))))
                    calls[i][2].append(x['id'])
        if d.get('type') == 'user' and isinstance(c, list):
            for x in c:
                if x.get('type') == 'tool_result' and x.get('tool_use_id') in uses:
                    results[len(calls) - 1].append((uses[x['tool_use_id']][0], size(x.get('content'))))
    return prompt or '', calls, uses, results


def processed_by_cause(calls, uses, results):
    n, by = len(calls), collections.Counter()
    by['baseline (system, tools, skill list, rules)'] = calls[0][0] * n
    for i in range(n - 1):
        delta = calls[i + 1][0] - calls[i][0]
        if delta <= 0: continue                    # compaction
        remain, out, ids = n - i - 1, calls[i][1], calls[i][2]
        share = collections.Counter()
        weight = sum(uses[t][1] for t in ids) or 1
        for t in ids: share[uses[t][0]] += out * uses[t][1] / weight
        if not ids: share['stage-2 messages / final text'] += out
        rs = results.get(i, [])
        total = sum(s for _, s in rs)
        rest = max(delta - out, 0)
        if not total: share['stage-2 messages / final text'] += rest
        for cat, s in rs: share[cat] += rest * s / (total or 1)
        for cat, v in share.items(): by[cat] += v * remain
    return by


def main():
    root = sys.argv[1] if len(sys.argv) > 1 else os.path.expanduser('~/.claude/projects/C--00P-apc-field-ui')
    flt = re.compile(sys.argv[2] if len(sys.argv) > 2 else '.')
    agg, rows = collections.Counter(), []
    for f in glob.glob(os.path.join(root, '*', 'subagents', 'agent-*.jsonl')):
        prompt, calls, uses, results = analyze(f)
        m = re.search(r'skill-test[\\/](\S+?)[\\/]PROMPT\.md', prompt)
        if not m or len(calls) < MIN_CALLS or not flt.search(m.group(1)): continue
        by = processed_by_cause(calls, uses, results)
        agg.update(by)
        verify = sum(1 for u in uses.values() if u[0].startswith('verify'))
        rows.append((m.group(1).replace('\\', '/'), len(calls), calls[0][0], calls[-1][0], sum(by.values()), sum(c[1] for c in calls), verify))
    if not rows:
        sys.exit('no demo transcripts matched')
    rows.sort()
    print('demo | calls | first ctx | final ctx | processed input | output | verify runs')
    for r in rows: print('%s | %d | %d | %d | %d | %d | %d' % r)
    n, total = len(rows), sum(agg.values())
    print('\n%d demos, avg calls %.1f, avg processed input %.0fk, avg output %.0fk' % (
        n, sum(r[1] for r in rows) / n, total / n / 1000, sum(r[5] for r in rows) / n / 1000))
    for k, v in agg.most_common(): print('%-45s %6.0fk  %4.1f%%' % (k, v / n / 1000, 100 * v / total))


if __name__ == '__main__':
    main()
