"""Refresh the Street Brawl Broker icon index. Requires Pillow and NumPy."""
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
        raise ValueError('Empty Broker icon: ' + item['class_name'])
    bins = np.clip(np.rint(values * 32 / norm), -7, 7).astype(int)
    return str(item['id']) + '\t' + ''.join(format(i + 7, 'x') for i in bins)


def main():
    lookup = {str(item['id']): item for item in json.loads(fetch(SOURCE))}
    items = []
    for line in (ROOT / 'broker.tsv').read_text(encoding='utf-8').splitlines():
        fields = line.split('\t')
        item = lookup[fields[9]]
        if item['class_name'] != fields[0]:
            raise ValueError('Wrong Broker item: ' + fields[0])
        items.append(item)
    if not items or len({item['id'] for item in items}) != len(items):
        raise ValueError('Missing or duplicate Broker IDs')
    with ThreadPoolExecutor(max_workers=5) as pool:
        rows = list(pool.map(shape, items))
    (ROOT / 'broker-shapes.tsv').write_bytes(('\n'.join(rows) + '\n').encode('ascii'))
    print('Broker shapes:', len(rows))


if __name__ == '__main__':
    main()
