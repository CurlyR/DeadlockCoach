"""Build the numerical shop-icon matching index. Requires Pillow and NumPy."""
import sys, pathlib, json, io, urllib.request
import numpy as np
from PIL import Image

root = pathlib.Path(__file__).resolve().parents[1]
source = 'https://api.deadlock-api.com/v1/assets/items/by-type/upgrade?language=koreana'
catalog = [row.split('\t')[0] for row in (root/'items.tsv').read_text(encoding='utf-8').splitlines()]
urls = {} if len(sys.argv)>1 else {str(e['id']):e.get('shop_image') for e in json.load(urllib.request.urlopen(source,timeout=30))}
lines=[]
for item in catalog:
    if len(sys.argv)>1:
        data = (pathlib.Path(sys.argv[1])/(item+'.png')).read_bytes()
    else:
        url=urls[item]
        if not url.startswith('https://assets-bucket.deadlock-api.com/'):
            raise ValueError('unexpected item host')
        data=urllib.request.urlopen(url,timeout=25).read()
    im=np.asarray(Image.open(io.BytesIO(data)).convert('RGB')).astype(float)
    # Match the same 129 spatial bins as QuickBuy. Drop the count badge.
    h,w,_=im.shape
    sample=(np.arange(48)+.5)/48
    a=im[(sample[:,None]*h).astype(int),(sample[None,:]*w).astype(int)] @ np.array([.29,.57,.14])
    y,x=np.indices((12,12))
    v=a.reshape(12,4,12,4).mean(axis=(1,3))[x-y<=6]
    v-=v.mean()
    q=np.clip(np.rint(v*32/np.linalg.norm(v)),-7,7).astype(int)
    lines.append(item+'\t'+''.join(format(i+7,'x') for i in q))
(root/'shapes.tsv').write_bytes(('\n'.join(lines)+'\n').encode('ascii'))
print('Item shapes:',len(lines))
