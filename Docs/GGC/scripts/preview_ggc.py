# -*- coding: utf-8 -*-
# Render pages with Hangul itself (its PDF export drops pictures on this layout) and build a preview PDF + contact sheet.
import os, sys, shutil
import win32com.client as win32
from PIL import Image

src = sys.argv[1]
pdf = sys.argv[2]
work = os.path.join(os.path.dirname(os.path.abspath(__file__)), "ggc")
tmp = os.path.join(work, "preview_src.hwp")
shutil.copyfile(src, tmp)
hwp = win32.gencache.EnsureDispatch("HWPFrame.HwpObject")
try:
    hwp.XHwpWindows.Item(0).Visible = False
    hwp.Open(tmp, "HWP", "forceopen:true")
    n = hwp.PageCount
    for i in range(n):
        hwp.CreatePageImage(os.path.join(work, "pv%d.bmp" % (i + 1)), i, 200, 24, "bmp")
finally:
    hwp.Clear(1)
    hwp.Quit()
ims = [Image.open(os.path.join(work, "pv%d.bmp" % (i + 1))).convert("RGB") for i in range(n)]
ims[0].save(pdf, save_all=True, append_images=ims[1:], resolution=200)
w, h = ims[0].size
sheet = Image.new("RGB", (w * n // 2, h // 2), "white")
for i, im in enumerate(ims):
    sheet.paste(im.resize((w // 2, h // 2)), (i * w // 2, 0))
sheet.save(os.path.join(os.path.dirname(os.path.abspath(__file__)), "sheet.png"))
print("pages", n)
