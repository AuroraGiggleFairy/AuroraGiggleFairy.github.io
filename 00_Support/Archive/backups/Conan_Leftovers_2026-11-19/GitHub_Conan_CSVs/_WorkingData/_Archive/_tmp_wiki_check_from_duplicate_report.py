import csv
import json
import re
import urllib.parse
import urllib.request
from pathlib import Path

src = Path('_WorkingData/DLCOnly_DuplicateNames_Report.csv')
out = Path('_WorkingData/DLCOnly_DuplicateNames_WikiChecked.csv')

id_pat = re.compile(r'^\|\s*id\s*=\s*(\d+)\s*$', re.IGNORECASE | re.MULTILINE)


def fetch_id(page: str, timeout: int = 6) -> str:
    q = urllib.parse.urlencode(
        {
            'action': 'parse',
            'page': page,
            'prop': 'wikitext',
            'formatversion': '2',
            'format': 'json',
        }
    )
    url = 'https://conanexiles.fandom.com/api.php?' + q
    req = urllib.request.Request(url, headers={'User-Agent': 'ConanAGF-WorkflowCheck/1.0'})
    try:
        with urllib.request.urlopen(req, timeout=timeout) as r:
            data = json.loads(r.read().decode('utf-8', errors='ignore'))
        parse = data.get('parse')
        if not parse:
            return ''
        wt = parse.get('wikitext') or ''
        m = id_pat.search(wt)
        return m.group(1) if m else ''
    except Exception:
        return ''


with src.open('r', encoding='utf-8-sig', newline='') as f:
    rows = list(csv.DictReader(f))

cache = {}


def cached_fetch(page: str) -> str:
    if page in cache:
        return cache[page]
    cache[page] = fetch_id(page)
    return cache[page]


out_rows = []
for r in rows:
    name = (r.get('Name') or '').strip()
    ids = [x.strip() for x in (r.get('IDs') or '').split(',') if x.strip()]
    slug = name.replace(' ', '_')

    wiki_item_id = cached_fetch(slug)
    wiki_knowledge_id = cached_fetch(slug + '_(Knowledge)')

    keep = []
    drop = []
    cls = 'Unresolved'

    if wiki_item_id and wiki_item_id in ids:
        keep.append(wiki_item_id)
    if wiki_knowledge_id and wiki_knowledge_id in ids:
        drop.append(wiki_knowledge_id)

    if keep and drop:
        cls = 'Inventory+KnowledgeCollision'
    elif keep:
        cls = 'InventoryResolved'
    elif drop:
        cls = 'KnowledgeOnlyInTable'
    else:
        cls = 'NoWikiIDMatch'

    out_rows.append(
        {
            **r,
            'WikiItemID': wiki_item_id,
            'WikiKnowledgeID': wiki_knowledge_id,
            'RecommendedKeepIDs': ','.join(sorted(set(keep))),
            'RecommendedDropIDs': ','.join(sorted(set(drop))),
            'WikiCheckClassification': cls,
        }
    )

fieldnames = list(rows[0].keys()) + [
    'WikiItemID',
    'WikiKnowledgeID',
    'RecommendedKeepIDs',
    'RecommendedDropIDs',
    'WikiCheckClassification',
]

with out.open('w', encoding='utf-8', newline='') as f:
    w = csv.DictWriter(f, fieldnames=fieldnames)
    w.writeheader()
    w.writerows(out_rows)

counts = {}
for r in out_rows:
    counts[r['WikiCheckClassification']] = counts.get(r['WikiCheckClassification'], 0) + 1

print(f'INPUT_ROWS={len(rows)}')
for k in sorted(counts):
    print(f'CLASS_{k}={counts[k]}')
print(f'OUTPUT={out.as_posix()}')
