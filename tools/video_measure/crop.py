import sys, cv2
src, dst, x0, y0, x1, y1, sc = sys.argv[1], sys.argv[2], *map(int, sys.argv[3:8])
im = cv2.imread(src)[y0:y1, x0:x1]
im = cv2.resize(im, None, fx=sc, fy=sc, interpolation=cv2.INTER_NEAREST)
step = 10
for x in range(x0 - x0 % step, x1, step):
    X = (x - x0) * sc
    if X < 0: continue
    c = (0, 255, 255) if x % 50 == 0 else (0, 90, 90)
    cv2.line(im, (X, 0), (X, im.shape[0]), c, 1)
    if x % 50 == 0: cv2.putText(im, str(x), (X + 2, 12), cv2.FONT_HERSHEY_SIMPLEX, 0.4, c, 1)
for y in range(y0 - y0 % step, y1, step):
    Y = (y - y0) * sc
    if Y < 0: continue
    c = (255, 0, 255) if y % 50 == 0 else (90, 0, 90)
    cv2.line(im, (0, Y), (im.shape[1], Y), c, 1)
    if y % 50 == 0: cv2.putText(im, str(y), (2, Y - 2), cv2.FONT_HERSHEY_SIMPLEX, 0.4, c, 1)
cv2.imwrite(dst, im)
