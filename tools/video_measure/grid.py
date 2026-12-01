import sys, cv2
src, dst = sys.argv[1], sys.argv[2]
step = int(sys.argv[3]) if len(sys.argv) > 3 else 50
im = cv2.imread(src)
h, w = im.shape[:2]
for x in range(0, w, step):
    cv2.line(im, (x, 0), (x, h), (0, 255, 255) if x % (step*2) == 0 else (0, 160, 160), 1)
    if x % (step*2) == 0: cv2.putText(im, str(x), (x+2, 12), cv2.FONT_HERSHEY_SIMPLEX, 0.4, (0, 255, 255), 1)
for y in range(0, h, step):
    cv2.line(im, (0, y), (w, y), (255, 0, 255) if y % (step*2) == 0 else (160, 0, 160), 1)
    if y % (step*2) == 0: cv2.putText(im, str(y), (2, y-2), cv2.FONT_HERSHEY_SIMPLEX, 0.4, (255, 0, 255), 1)
cv2.imwrite(dst, im)
