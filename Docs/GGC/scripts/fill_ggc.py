# -*- coding: utf-8 -*-
import os, sys, re, shutil
import win32com.client as win32
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import content_ggc as C

SRC = r"C:\Users\Smin\Downloads\2026 추계 GGC 전시양식(2026년 수정).hwp"
OUTDIR = r"C:\Users\Smin\Programming\Incremental\Docs\GGC"
OUT = os.path.join(OUTDIR, sys.argv[1] if len(sys.argv) > 1 else "Incremental_GGC_작품소개서.hwp")
FIG_W = 68.0
CAP_FACE = "-윤고딕120"
BODY_FACE = "한양신명조"
FIG = {k: os.path.join(OUTDIR, v) for k, v in
       {"g1": "g1_run.png", "g2": "g2_result_tree.png", "g3": "g3_blackhole.png", "g4": "g4_growth.png"}.items()}

shutil.copyfile(SRC, OUT)
hwp = win32.gencache.EnsureDispatch("HWPFrame.HwpObject")
try:
    hwp.XHwpWindows.Item(0).Visible = False
    if not hwp.Open(OUT, "HWP", "forceopen:true"):
        raise SystemExit("open failed")
    A = hwp.HAction
    P = hwp.HParameterSet

    def run(n): A.Run(n)

    def text(s):
        if not s: return
        ps = P.HInsertText; A.GetDefault("InsertText", ps.HSet); ps.Text = s; A.Execute("InsertText", ps.HSet)

    def char(bold=None, height=None, face=None):
        ps = P.HCharShape; A.GetDefault("CharShape", ps.HSet)
        if bold is not None: ps.Bold = 1 if bold else 0
        if height is not None: ps.Height = height
        if face is not None:
            ps.FaceNameHangul = ps.FaceNameLatin = ps.FaceNameHanja = face
            ps.FaceNameJapanese = ps.FaceNameOther = ps.FaceNameSymbol = ps.FaceNameUser = face
            ps.FontTypeHangul = ps.FontTypeLatin = ps.FontTypeHanja = 1
            ps.FontTypeJapanese = ps.FontTypeOther = ps.FontTypeSymbol = ps.FontTypeUser = 1
        A.Execute("CharShape", ps.HSet)

    def rich(s):
        for part in re.split(r"(\*\*.+?\*\*)", s):
            if part.startswith("**") and part.endswith("**"):
                char(bold=True); text(part[2:-2]); char(bold=False)
            else:
                text(part)

    def align(kind):
        ps = P.HParaShape; A.GetDefault("ParagraphShape", ps.HSet)
        ps.AlignType = {"justify": 0, "left": 1, "center": 3}[kind]
        A.Execute("ParagraphShape", ps.HSet)

    def find(s, from_begin=True):
        if from_begin: run("MoveDocBegin")
        ps = P.HFindReplace; A.GetDefault("RepeatFind", ps.HSet)
        ps.FindString = s; ps.IgnoreMessage = 1; ps.Direction = hwp.FindDir("Forward"); ps.FindType = 1
        return A.Execute("RepeatFind", ps.HSet)

    def replace_all(a, b):
        ps = P.HFindReplace; A.GetDefault("AllReplace", ps.HSet)
        ps.FindString = a; ps.ReplaceString = b; ps.IgnoreMessage = 1; ps.Direction = hwp.FindDir("AllDoc")
        return A.Execute("AllReplace", ps.HSet)

    def para_of(s, from_begin=True):
        assert find(s, from_begin), s
        run("Cancel")
        return hwp.GetPos()[1]

    def para_end(para):
        hwp.SetPos(0, para, 0); run("MoveParaEnd")
        return hwp.GetPos()[2]

    def delete_paras(p0, p1):
        """Deletes the text of paragraphs p0..p1 and the breaks between them; the cursor stays in p0."""
        hwp.SelectText(p0, 0, p1, para_end(p1))
        run("Delete")

    def replace_para(s, new, from_begin=True):
        """Replaces the whole paragraph holding s, in whatever list it is (body or a table cell)."""
        assert find(s, from_begin), s
        run("Cancel"); run("MoveParaBegin"); run("MoveSelParaEnd"); run("Delete")
        for i, t in enumerate(new.split(chr(10))):
            if i: run("BreakLine")
            text(t)

    def write_items(items):
        first = True
        for it in items:
            if not first: run("BreakPara")
            first = False
            if isinstance(it, str):
                align("justify"); rich(it)
            elif it[0] == "H":
                align("justify"); char(bold=True); text(it[1]); char(bold=False)
            elif it[0] == "CAP":
                # Form: "[그림 n]" in 윤고딕120, the description in 한양신명조, both 8.5pt.
                align("center"); char(height=850)
                m = re.match(r"(\[그림 \d+\])(.*)", it[1])
                if m:
                    char(face=CAP_FACE); text(m.group(1)); char(face=BODY_FACE); text(m.group(2))
                else:
                    text(it[1])
                char(height=C_BODY_H)
            elif it[0] == "FIG":
                align("center"); text("§%s§" % it[0 + 1])
        # leave the next paragraph (if any) alone

    def last_para():
        run("MoveDocEnd")
        return hwp.GetPos()[1]

    # body character height of the guidance paragraphs (kept for body text after captions)
    para_of("“왜 이 게임을 만들었는가”")
    ps = P.HCharShape; A.GetDefault("CharShape", ps.HSet); C_BODY_H = ps.Height
    print("body height", C_BODY_H)

    # 3) title block
    replace_para("(작품 개요 → 핵심 기능", C.SUMMARY)
    align("justify")
    replace_para("OO대학교(소속)", C.AFFIL)
    replace_para("홍길동, 유관순, 이순신", C.AUTHORS)
    replace_para("전쟁 상황 탈출을 통한", C.TITLE)
    n = replace_all("논문제목(‘쪽’->‘바탕쪽’을 클릭, 짝수 쪽에서 논문 제목 입력 후 ‘닫기’ 클릭)", C.TITLE_HEADER)
    print("header replace", n)

    # 1) the notice block at the end goes
    p = para_of("[작성시 유의사항]")
    delete_paras(p, last_para())
    # drop the now empty trailing paragraph(s)
    for _ in range(5):
        lp = last_para()
        hwp.SetPos(0, lp, 0); run("MoveSelParaEnd")
        t = hwp.GetTextFile("TEXT", "saveblock") or ""
        run("Cancel")
        if t.strip() or lp == 0: break
        run("MoveDocEnd"); run("DeleteBack")

    # 2) sections, last first so paragraph numbers above stay valid
    p0 = para_of("“무엇을 얻었고")
    delete_paras(p0, last_para()); hwp.SetPos(0, p0, 0); write_items(C.S3)
    p0 = para_of("“어떻게 만들었는가”"); p1 = para_of("분량: 약 2/3~1쪽")
    delete_paras(p0, p1); hwp.SetPos(0, p0, 0); write_items(C.S2)
    p0 = para_of("“왜 이 게임을 만들었는가”"); p1 = para_of("분량: 약 1/3쪽 (글 위주")
    delete_paras(p0, p1); hwp.SetPos(0, p0, 0); write_items(C.S1)

    # 4) pictures
    for key in ("g1", "g2", "g3", "g4"):
        assert find("§%s§" % key), key
        run("Delete")
        w, h = Image.open(FIG[key]).size
        hwp.InsertPicture(FIG[key], True, 1, False, False, 0, int(round(FIG_W)), int(round(FIG_W * h / w)))

    hwp.SaveAs(OUT, "HWP", "")
    print("pages", hwp.PageCount)
finally:
    hwp.Clear(1)
    hwp.Quit()
print("saved", OUT)
