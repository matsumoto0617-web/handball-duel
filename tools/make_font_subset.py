"""
日本語フォントを、ゲームで使う文字だけに絞って小さくする（ブラウザ版の読み込みを軽くするため）。
Assets/Scripts と Assets/WebGLTemplates の中の文字＋かな・英数字を集め、
Noto Sans JP Bold から必要な字だけ取り出して Assets/Resources/Fonts/HandballJP.ttf に書き出す。

使い方:
  pip install fonttools
  python tools/make_font_subset.py <NotoSansJP-Bold.ttf のパス>
画面の文言（日本語）を増やしたら、もう一度実行する。
"""
import pathlib
import sys

from fontTools import subset

ROOT = pathlib.Path(__file__).resolve().parent.parent
src = sys.argv[1] if len(sys.argv) > 1 else "NotoSansJP_700Bold.ttf"
out = ROOT / "Assets" / "Resources" / "Fonts" / "HandballJP.ttf"

chars = set()
for folder in ("Assets/Scripts", "Assets/Editor", "Assets/WebGLTemplates"):
    for p in (ROOT / folder).rglob("*"):
        if p.suffix in (".cs", ".html", ".json"):
            chars.update(p.read_text(encoding="utf-8"))
# 英数字・記号・かな・全角記号はすべて入れておく
chars.update(chr(c) for c in range(0x20, 0x7F))
chars.update(chr(c) for c in range(0x3000, 0x30FF + 1))
chars.update(chr(c) for c in range(0xFF01, 0xFF5E + 1))
chars.update("…・ー−〜「」『』（）！？％＋：、。")
# 選手名エディットで実名を入れられるよう、JIS第1・第2水準の漢字（Shift_JISで表せる字）もすべて入れる
for hi in range(0x81, 0xF0):
    for lo in range(0x40, 0xFD):
        try:
            chars.add(bytes([hi, lo]).decode("cp932"))
        except UnicodeDecodeError:
            pass
text = "".join(sorted(c for c in chars if c.isprintable()))

opts = subset.Options()
opts.layout_features = ["*"]
opts.name_IDs = ["*"]
opts.notdef_outline = True
font = subset.load_font(src, opts)
sub = subset.Subsetter(opts)
sub.populate(text=text)
sub.subset(font)
out.parent.mkdir(parents=True, exist_ok=True)
subset.save_font(font, str(out), opts)
print(f"{len(text)} 文字 → {out} ({out.stat().st_size // 1024} KB)")
