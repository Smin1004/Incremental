# -*- coding: utf-8 -*-
import os, sys, re, shutil
import win32com.client as win32
from PIL import Image
sys.path.insert(0, os.path.dirname(__file__))
import content as C

SRC = r"C:\Users\Smin\Downloads\2026 추계_캡스톤디자인발표 양식.hwp"
OUTDIR = r"C:\Users\Smin\Programming\Incremental\Docs\Capstone"
OUT = os.path.join(OUTDIR, "Incremental_발표원고_v4.hwp")
PDF = os.path.join(OUTDIR, "Incremental_발표원고_v4.pdf")
FIG = {
    "fig1": os.path.join(OUTDIR, "fig1_screens.png"),
    "fig2": os.path.join(OUTDIR, "fig2_loop.png"),
    "fig3": os.path.join(OUTDIR, "fig3_abilities_ending.png"),
    "fig4": os.path.join(OUTDIR, "fig4_gallery.png"),
    "fig5": os.path.join(OUTDIR, "fig5_title.png"),
    "fig6": os.path.join(OUTDIR, "fig6_charts.png"),
    "fig7": os.path.join(OUTDIR, "fig7_ring_growth.png"),
}
FIG_W = float(sys.argv[1]) if len(sys.argv) > 1 else 66.0
FIG1_W = float(sys.argv[2]) if len(sys.argv) > 2 else 67.0

shutil.copyfile(SRC, OUT)
hwp = win32.gencache.EnsureDispatch("HWPFrame.HwpObject")
hwp.XHwpWindows.Item(0).Visible = False
if not hwp.Open(OUT, "HWP", "forceopen:true"):
    hwp.Quit()
    raise SystemExit("open failed")
A = hwp.HAction
P = hwp.HParameterSet


def run(name):
    A.Run(name)


def text(s):
    if not s:
        return
    ps = P.HInsertText
    A.GetDefault("InsertText", ps.HSet)
    ps.Text = s
    A.Execute("InsertText", ps.HSet)


def bold_on():
    ps = P.HCharShape
    A.GetDefault("CharShape", ps.HSet)
    ps.Bold = 1
    A.Execute("CharShape", ps.HSet)


def bold_off():
    ps = P.HCharShape
    A.GetDefault("CharShape", ps.HSet)
    ps.Bold = 0
    A.Execute("CharShape", ps.HSet)


def rich(s):
    parts = re.split(r"(\*\*.+?\*\*)", s)
    for part in parts:
        if part.startswith("**") and part.endswith("**"):
            bold_on(); text(part[2:-2]); bold_off()
        else:
            text(part)


def find(s):
    run("MoveDocBegin")
    ps = P.HFindReplace
    A.GetDefault("RepeatFind", ps.HSet)
    ps.FindString = s
    ps.IgnoreMessage = 1
    ps.Direction = hwp.FindDir("Forward")
    ps.FindType = 1
    return A.Execute("RepeatFind", ps.HSet)


def replace_all(a, b):
    ps = P.HFindReplace
    A.GetDefault("AllReplace", ps.HSet)
    ps.FindString = a
    ps.ReplaceString = b
    ps.IgnoreMessage = 1
    ps.Direction = hwp.FindDir("AllDoc")
    return A.Execute("AllReplace", ps.HSet)


def select_para_of(prefix):
    ok = find(prefix)
    if not ok:
        raise RuntimeError("not found: " + prefix)
    run("Cancel")
    run("MoveParaBegin")
    run("MoveSelParaEnd")
    run("Delete")


def align(kind, zero_indent=False):
    ps = P.HParaShape
    A.GetDefault("ParagraphShape", ps.HSet)
    ps.AlignType = {"justify": 0, "left": 1, "center": 3}[kind]
    if zero_indent:
        ps.Indentation = 0
        ps.LeftMargin = 0
    A.Execute("ParagraphShape", ps.HSet)


def write_items(items):
    first = True
    for it in items:
        if not first:
            run("BreakPara")
        first = False
        if isinstance(it, str):
            align("justify"); rich(it)
        elif it[0] == "H":
            align("justify"); bold_on(); text(it[1]); bold_off()
        elif it[0] == "NOTE":
            align("left"); text(it[1])
        elif it[0] == "CAP":
            align("center"); text(it[1])
        elif it[0] in ("FIG", "TBL"):
            align("center"); text("§%s§" % it[1])


def para_text(para):
    hwp.SetPos(0, para, 0)
    run("MoveSelParaEnd")
    t = hwp.GetTextFile("TEXT", "saveblock") or ""
    run("Cancel")
    return t


def drop_empty_before(heading):
    assert find(heading), heading
    run("Cancel")
    lst, para, pos = hwp.GetPos()
    n = 0
    while para - n - 1 > 0 and not para_text(para - n - 1).strip():
        n += 1
    if n == 0:
        return 0
    keep = para - n - 1
    hwp.SetPos(0, keep, 0)
    run("MoveParaEnd")
    _, kp, kpos = hwp.GetPos()
    hwp.SelectText(keep, kpos, para - 1, 0)
    run("Delete")
    return n


def ctrls():
    c = hwp.HeadCtrl
    out = []
    while c is not None:
        try:
            out.append(c)
            c = c.Next
        except Exception:
            break
    return out


def insert_picture(path, wmm):
    w, h = Image.open(path).size
    hmm = wmm * h / w
    return hwp.InsertPicture(path, True, 1, False, False, 0, int(round(wmm)), int(round(hmm)))


try:
    # 1) delete the notice box (last top-level table) and swap the figure 1 picture
    cs = ctrls()
    tbls = [c for c in cs if c.CtrlID == "tbl"]
    notice = tbls[-1]
    hwp.DeleteCtrl(notice)
    pic = [c for c in ctrls() if c.CtrlID == "gso" and c.Properties.Item("Height") > 5000][0]
    hwp.SetPosBySet(pic.GetAnchorPos(0))
    hwp.DeleteCtrl(pic)
    insert_picture(FIG["fig1"], FIG1_W)
    replace_all("[작품 이미지에 대한 설명]", C.FIG1_CAPTION)

    # 2) title block and summary
    replace_all("작품제목을입력하세요", C.TITLE)
    select_para_of("[해결하려는 문제와 개발 목표")
    text(C.SUMMARY)
    replace_all("[주제어 1], [주제어 2], [주제어 3]", C.KEYWORDS)
    replace_all("  (3~5개)", "")
    replace_all("(3~5개)", "")

    # 3) sections
    select_para_of("[개발 배경과 대상 이용자")
    write_items(C.S1)
    select_para_of("[게임의 경우 핵심 게임 규칙")
    write_items(C.S2)
    select_para_of("[실제로 구현한 주요 기능과 완성 범위")
    write_items(C.S3)
    select_para_of("[개발 목표의 달성 정도와 작품의 의의")
    write_items(C.S4 + [("H", "참고문헌")] + [("NOTE", r) for r in C.REFS])

    # 4) move the template figure table to its marker
    figtbl = [c for c in ctrls() if c.CtrlID == "tbl" and abs(c.Properties.Item("Width") - 19704) < 50][0]
    hwp.SetPosBySet(figtbl.GetAnchorPos(0))
    hwp.FindCtrl()
    run("Cut")
    # report what is left where the table was, then drop the empty paragraph
    run("MoveSelParaEnd")
    left_txt = hwp.GetTextFile("TEXT", "saveblock") or ""
    print("left after cut:", repr(left_txt))
    run("Cancel")
    if not left_txt.strip():
        run("DeleteBack")
    assert find("§fig1§")
    run("Delete")
    run("Paste")

    # 5) figures and tables at markers
    for key in ("fig2", "fig3", "fig4", "fig5", "fig6", "fig7"):
        assert find("§%s§" % key), key
        run("Delete")
        insert_picture(FIG[key], FIG_W)

    if find("§tbl1§"):
        run("Delete")
        rows, cols = len(C.TABLE1), len(C.TABLE1[0])
        ps = P.HTableCreation
        A.GetDefault("TableCreate", ps.HSet)
        ps.Rows = rows
        ps.Cols = cols
        ps.WidthType = 0
        ps.HeightType = 0
        ps.CreateItemArray("ColWidth", cols)
        for i, mm in enumerate((27.0, 20.0, 20.0)):
            ps.ColWidth.SetItem(i, hwp.MiliToHwpUnit(mm))
        ps.TableProperties.TreatAsChar = 1
        A.Execute("TableCreate", ps.HSet)
        for r, row in enumerate(C.TABLE1):
            for ci, cell in enumerate(row):
                align("center", True)
                cps = P.HCharShape
                A.GetDefault("CharShape", cps.HSet)
                cps.Height = 850
                A.Execute("CharShape", cps.HSet)
                if r == 0:
                    bold_on(); text(cell); bold_off()
                else:
                    text(cell)
                if not (r == rows - 1 and ci == cols - 1):
                    run("TableRightCell")
        run("Cancel")

    for hd in ("1. 개발 배경 및 목표", "2. 기획 및 설계", "3. 구현 및 검증 결과", "4. 결론 및 활용 계획"):
        print("empty paras dropped before", hd, drop_empty_before(hd))
    # drop empty paragraphs left at the end of the template
    for _ in range(20):
        run("MoveDocEnd")
        _, lp, _ = hwp.GetPos()
        if lp == 0 or para_text(lp).strip():
            break
        run("MoveDocEnd")
        run("DeleteBack")
    print("last para", hwp.GetPos(), repr(para_text(hwp.GetPos()[1])[:30]))
    hwp.SaveAs(OUT, "HWP", "")
    print("pages", hwp.PageCount)
    # PDF export drops pictures on this layout; make a preview from CreatePageImage instead
    print("saved", OUT)
finally:
    hwp.Clear(1)
    hwp.Quit()
