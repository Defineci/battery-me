# one-time import: copies v3.0 from the old repository and applies the 3.1 line edits
import io, os, shutil, subprocess, sys
old = sys.argv[1]
here = os.path.dirname(os.path.abspath(__file__))
for name in subprocess.check_output(['git', '-C', old, 'ls-files'], text=True).split('\n'):
    if name and not name.startswith('.github/'):
        os.makedirs(os.path.dirname(name) or '.', exist_ok=True)
        shutil.copy(os.path.join(old, name), name)
edits, path = {}, None
for part in sorted(n for n in os.listdir(here) if n.endswith('.txt')):
    for line in io.open(os.path.join(here, part), encoding='utf-8').read().split('\n'):
        if line.startswith('=== '):
            path = None if line == '=== end' else line[4:]
        elif line.startswith('@@ '):
            start, count = map(int, line[3:].split())
            edits.setdefault(path, []).append((start, count, []))
        elif path:
            edits[path][-1][2].append(line)
for path, ops in edits.items():
    lines = io.open(path, encoding='utf-8', newline='').read().split('\n')
    for start, count, new in sorted(ops, reverse=True):
        lines[start - 1:start - 1 + count] = new
    io.open(path, 'w', encoding='utf-8', newline='').write('\n'.join(lines))
