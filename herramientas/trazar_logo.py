import sys, numpy as np, potrace
from PIL import Image
src, dst = sys.argv[1], sys.argv[2]
img = Image.open(src).convert('L')
a = np.array(img) < 128                       # negro = silueta
ys, xs = np.where(a); x0, y0, x1, y1 = xs.min(), ys.min(), xs.max(), ys.max()
a = a[y0:y1+1, x0:x1+1]
bm = potrace.Bitmap(~a)
path = bm.trace(turdsize=40, alphamax=1.0, opticurve=True, opttolerance=0.4)
f = lambda p: f"{p.x:.1f} {p.y:.1f}"
d = []
for c in path:
    d.append("M" + f(c.start_point))
    for s in c.segments:
        d.append(("C" + f(s.c1) + " " + f(s.c2) + " " + f(s.end_point)) if not s.is_corner else ("L" + f(s.c) + " " + f(s.end_point)))
    d.append("Z")
w, h = a.shape[1], a.shape[0]
open(dst, 'w').write(f'{w} {h}\n' + "".join(d))
print(w, h, len("".join(d)), len(path))
