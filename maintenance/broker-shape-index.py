"""Refresh the Broker or Street Brawl legendary icon index. Requires Pillow and NumPy."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import io
import json
import pathlib
import urllib.request

import numpy as np
from PIL import Image


ROOT = pathlib.Path(__file__).resolve().parents[1]
SOURCE = 'https://api.deadlock-api.com/v1/assets/items/by-type/upgrade?language=koreana'
HOST = 'https://assets-bucket.deadlock-api.com/'


def fetch(url):
    request = urllib.request.Request(url, headers={'User-Agent': 'DeadlockCoach (icon feature maintenance)'})
    with urllib.request.urlopen(request, timeout=25) as response:
        return response.read()


def shape(item):
    url = item['shop_image']
    if not url.startswith(HOST):
        raise ValueError('Unexpected item host')
    with Image.open(io.BytesIO(fetch(url))) as icon:
        pixels = np.asarray(icon.convert('RGB'), dtype=float)
    # Same 129 luminance bins, badge exclusion and quantization as shape-index.py.
    h, w, _ = pixels.shape
    sample = (np.arange(48) + .5) / 48
    data = pixels[(sample[:, None] * h).astype(int), (sample[None, :] * w).astype(int)]
    y, x = np.indices((12, 12))
    values = (data @ np.array([.29, .57, .14])).reshape(12, 4, 12, 4).mean(axis=(1, 3))[x-y <= 6]
    values -= values.mean()
    norm = np.linalg.norm(values)
    if len(values) != 129 or norm == 0:
        raise ValueError('Empty item icon: ' + item['class_name'])
    bins = np.clip(np.rint(values * 32 / norm), -7, 7).astype(int)
    return str(item['id']) + '\t' + ''.join(format(i + 7, 'x') for i in bins)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--legendary', action='store_true',
                        help='Build brawl-shapes.tsv from Tier 5 in draft-items.tsv. Default: build broker-shapes.tsv.')
    legendary = parser.parse_args().legendary
    catalog = 'draft-items.tsv' if legendary else 'broker.tsv'
    output = 'brawl-shapes.tsv' if legendary else 'broker-shapes.tsv'
    label = 'Legendary' if legendary else 'Broker'
    lookup = {str(item['id']): item for item in json.loads(fetch(SOURCE))}
    items = []
    for line in (ROOT / catalog).read_text(encoding='utf-8').splitlines():
        fields = line.split('\t')
        if legendary:
            if fields[3] != '5':
                continue
            item = lookup[fields[0]]
            if item['name'] != fields[1]:
                raise ValueError('Wrong legendary item: ' + fields[1])
        else:
            item = lookup[fields[9]]
            if item['class_name'] != fields[0]:
                raise ValueError('Wrong Broker item: ' + fields[0])
        items.append(item)
    if legendary and len(items) != 17:
        raise ValueError(f'Expected 17 legendary items, found {len(items)}')
    if not items or len({item['id'] for item in items}) != len(items):
        raise ValueError(f'Missing or duplicate {label} IDs')
    with ThreadPoolExecutor(max_workers=5) as pool:
        rows = list(pool.map(shape, items))
    (ROOT / output).write_bytes(('\n'.join(rows) + '\n').encode('ascii'))
    print(label + ' shapes:', len(rows))


if __name__ == '__main__':
    main()
