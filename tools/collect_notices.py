"""Collect the release's dependency notices from a locked Windows Rust build.

Usage: python tools/collect_notices.py BUILD_DIR DEPS_TREE_TXT [--mpl OUTPUT_DIR]
See docs/BUILD.md for cargo tree flags. No network access.
"""
from pathlib import Path
import argparse, hashlib, json, re, shutil, tomllib, collections, sys

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('build_dir', type=Path)
parser.add_argument('tree', type=Path)
parser.add_argument('--mpl', type=Path)
args = parser.parse_args()
root = Path(__file__).resolve().parents[1]
stage = args.build_dir.resolve()
registry, = (stage / 'cargo/registry/src').glob('index.crates.io-*')
cache = stage / 'cargo/registry/cache' / registry.name
pins = {p['origin'].split('/')[-1]: p for p in json.loads(
    (root / 'WSS/构建记录/pinned-git-sources.json').read_text('utf-8-sig'))}
packages = tomllib.loads((root / 'WSS/构建记录/Cargo.lock').read_text('utf-8-sig'))['package']
checksums = {(p['name'],p['version']): p['checksum'] for p in packages if 'checksum' in p}
target = root / 'third-party'
target.mkdir(exist_ok=True)
supplement = target / 'licenses'
extras = json.loads((supplement / 'sources.json').read_text('utf8'))
notes = {}
notices = []
mpl = []
no_file = []
seen = set()

def text_file(f):
    raw = f.read_bytes()
    if b'\0' in raw:
        raise ValueError('Not a text file ' + f.name)
    try:
        return raw.decode('utf-8-sig')
    except UnicodeDecodeError:
        return raw.decode('latin-1')

def include(text):
    text = '\n'.join(x.rstrip() for x in text.strip().splitlines())
    if not text:
        raise ValueError('empty notice')
    key = hashlib.sha256(text.encode()).hexdigest()[:16]
    previous = notes.setdefault(key, text)
    if previous != text:
        raise ValueError('text ID collision')
    return key

def find_notices(folder, top_only=False):
    for f in (folder.iterdir() if top_only else folder.rglob('*')):
        if not re.match(r'^(?:(?:license|licence|copyright|copying|notices?|unlicense|patents)(?:$|[-_. ]))', f.name, re.I):
            continue
        if f.suffix.lower() in {'.rs','.py','.js','.ts','.cc','.go','.sh','.c','.h','.toml','.json','.lock','.zip','.html','.xml','.png','.jpg'}:
            continue
        if f.is_file() and 0 < f.stat().st_size < 500000:
            yield f

def backup_source(archive, expected):
    with archive.open('rb') as stream:
        actual = hashlib.file_digest(stream, 'sha256').hexdigest()
    if actual != expected:
        raise ValueError('Unexpected hash ' + archive.name)
    if args.mpl is not None:
        args.mpl.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(archive, args.mpl / archive.name)

upstream = stage / 'source'
up_url = 'https://github.com/openai/codex/tree/rust-v0.177.4'
ap = include(text_file(upstream / 'LICENSE'))
up_note = include(text_file(upstream / 'NOTICE'))
extra = sorted(find_notices(upstream / 'third_party'))
extra_refs = [f'{f.relative_to(upstream).as_posix()} = {include(text_file(f))}' for f in extra]
lines = sorted(set(args.tree.read_text('utf-8-sig').replace(' (*)','').splitlines()))
for line in lines:
    m = re.fullmatch(r'(\S+) v(\S+)(?: \(proc-macro\))?(?: \((.+)\))?\|\|\|(.+)', line)
    if not m:
        raise ValueError('Unexpected cargo tree entry: ' + line[:88])
    name, ver, location, expression = m.groups()
    ident = name + ' ' + ver
    if ident in seen:
        raise ValueError('Duplicate ' + ident)
    seen.add(ident)
    directory = Path(location) if location else registry / (name + '-' + ver)
    pkg = tomllib.loads((directory / 'Cargo.toml').read_text('utf-8-sig'))['package']
    if pkg['name'] != name:
        raise ValueError(ident)
    auth = pkg.get('authors') or []
    if not isinstance(auth,list):
        auth = []
    refs = set()
    if directory.is_relative_to(upstream):
        url = up_url + '/' + directory.relative_to(upstream).as_posix()
        refs.update([ap, up_note])
        files = list(find_notices(directory, True))
    elif directory.is_relative_to(stage / 'vendor'):
        slug = directory.relative_to(stage / 'vendor').parts[0]
        repo = stage / 'vendor' / slug
        pin = pins[slug]
        url = 'https://github.com/' + pin['origin'] + '/tree/' + pin['commit']
        files = list(find_notices(repo))
        if 'MPL-2.0' in expression:
            archive = stage / (slug + '.tar.gz')
            backup_source(archive, pin['sha256'])
            mpl.append((ident,url,archive.name,pin['sha256']))
    elif location is None:
        url = f'https://crates.io/crates/{name}/{ver}'
        files = list(find_notices(directory))
        if 'MPL-2.0' in expression:
            archive = cache / f'{name}-{ver}.crate'
            expected = checksums[name,ver]
            backup_source(archive,expected)
            mpl.append((ident, f'https://crates.io/api/v1/crates/{name}/{ver}/download',
                        archive.name, expected))
    else:
        raise ValueError('Unexpected path: ' + ident)
    for file in files:
        refs.add(include(text_file(file)))
    additional = extras.get(name + '-' + ver)
    if additional:
        refs.add(include(text_file(supplement / additional['file'])))
    if not refs:
        no_file.append((ident, expression))
        if 'Apache-2.0' in expression:
            refs.add(ap)
        elif expression == 'MIT':
            orig = text_file(root / 'LICENSE')
            grant = orig[orig.index('Permission is hereby'):]
            refs.add(include('MIT License\n\n' + grant))
    if not refs:
        raise ValueError('No corresponding license text: ' + ident)
    attribution = ' • '.join(auth) if auth else ''
    notices.append('\n'.join(x for x in [ident + '  |  ' + expression, url, attribution,
                          'Texts: ' + ' '.join(sorted(refs))] if x))
print(len(notices), 'packages,',len(notes), 'notice texts,', len(mpl), 'MPL entries')
print('Using shared license text:', len(no_file))
title = """CodexLinkWatch — third-party software notices
Windows x86_64-pc-windows-msvc, codex-cli 0.177.4, normal dependency tree.
Scope includes procedural macros. Presence in the graph need not imply inclusion
in the final executable. License expressions come from package metadata.
Where alternatives apply, this distribution uses the permissive option
(in particular Apache-2.0 where offered as an alternative to GPL-2.0-only).
Texts below are grouped by content with normalized whitespace. See the
linked sources for original files and notices. For packages distributed
without separate texts we also use the shared permissive text where applicable.
See WSS/NOTICE for changes and third-party/MPL-SOURCES.md for source access.

Additional upstream notices
"""
body = title + '\n'.join(extra_refs) + '\n\nDependency index\n\n' + '\n\n'.join(notices)
body += '\n\nLicense and attribution texts\n\n'
body += '\n\n'.join(f'================ {k} ================\n{v}' for k,v in sorted(notes.items()))
if str(stage).casefold() in body.casefold():
    raise ValueError('Local path in notice file')
(target / 'NOTICES.txt').write_text(body+'\n', encoding='utf-8', newline='\n')
head = """# MPL 2.0 组件源码 · MPL 2.0 component sources

下表链接到构建时使用的组件源码。完整 Windows 发行包还在同目录的 `MPL-sources/` 附带原始源码归档。
`.crate` 和 `.tar.gz` 均可用支持 gzip 和 tar 的工具解开。两个 nucleo 组件共用一份源码。
这些组件的源码按 [Mozilla Public License 2.0](https://www.mozilla.org/MPL/2.0/) 提供，未改动其实现。
SHA-256 校验的是原始归档文件。出处和许可文本见 [NOTICES.txt](NOTICES.txt)。

The links below point to the source used for this build. The Windows ZIP also includes the original archives in `MPL-sources/` next to this file.
Extract `.crate` and `.tar.gz` with a gzip and tar reader. Both nucleo packages share one archive.
The components are provided unchanged under the [Mozilla Public License 2.0](https://www.mozilla.org/MPL/2.0/).
Each SHA-256 covers the original archive. See [NOTICES.txt](NOTICES.txt) for attribution and licenses.

| 组件及源码 / Component and source | 附带文件 / Archive | SHA-256 |
| --- | --- | --- |
"""
rows = [f'| [{i}]({u}) | `{n}` | `{h}` |' for i,u,n,h in mpl]
(target / 'MPL-SOURCES.md').write_text(head+'\n'.join(rows)+'\n',encoding='utf-8',newline='\n')
