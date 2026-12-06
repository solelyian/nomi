"""Generate design/tokens/tokens.css and Nomi.WinUI/Tokens.g.cs from tokens.json.

usage: python build.py           write both files and the App.xaml theme colours
       python build.py --check   fail if they are stale, App.xaml colours differ from tokens.json,
                                 or a contrast pair misses its WCAG ratio or APCA Lc minimum
Colours are oklch(L C H), oklch(L C H / alpha), #RRGGBB or #AARRGGBB.
Mockups link tokens.css and the app compiles Tokens.g.cs, so both read the same values.
"""
import json, math, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
CSS = os.path.join(HERE, "tokens.css")
CS = os.path.join(ROOT, "Nomi.WinUI", "Tokens.g.cs")
APP = os.path.join(ROOT, "Nomi.WinUI", "App.xaml")
DEMO = os.path.join(ROOT, "design", "clairiere-demo.html")
TIER_KEYS = ("minWidth", "title", "heading", "body", "small", "label", "figure", "icon", "pad", "gap", "radius", "rail", "aside", "bar")

def oklch_to_srgb(l, c, h):
    a, b = c * math.cos(math.radians(h)), c * math.sin(math.radians(h))
    l_ = (l + 0.3963377774 * a + 0.2158037573 * b) ** 3
    m_ = (l - 0.1055613458 * a - 0.0638541728 * b) ** 3
    s_ = (l - 0.0894841775 * a - 1.2914855480 * b) ** 3
    lin = (4.0767416621 * l_ - 3.3077115913 * m_ + 0.2309699292 * s_,
           -1.2684380046 * l_ + 2.6097574011 * m_ - 0.3413193965 * s_,
           -0.0041960863 * l_ - 0.7034186147 * m_ + 1.7076147010 * s_)
    enc = lambda x: 12.92 * x if x <= 0.0031308 else 1.055 * x ** (1 / 2.4) - 0.055
    return tuple(round(enc(min(1, max(0, x))) * 255) for x in lin)

def to_hex(value):
    """#RRGGBB, or #AARRGGBB when translucent, for an OKLCH or hex token."""
    m = re.fullmatch(r"oklch\(\s*([\d.]+)\s+([\d.]+)\s+([\d.]+)\s*(?:/\s*([\d.]+))?\s*\)", value.strip())
    if not m:
        return value.upper()
    r, g, b = oklch_to_srgb(float(m[1]), float(m[2]), float(m[3]))
    alpha = 255 if m[4] is None else round(float(m[4]) * 255)
    return (f"#{alpha:02X}" if alpha < 255 else "#") + f"{r:02X}{g:02X}{b:02X}"

def oklch_rgb(value):
    v = to_hex(value).lstrip("#")[-6:]
    return tuple(int(v[i:i + 2], 16) for i in (0, 2, 4))

def argb(value):
    v = to_hex(value).lstrip("#")
    v = v if len(v) == 8 else "FF" + v
    return tuple(int(v[i:i + 2], 16) for i in (2, 4, 6)), int(v[:2], 16) / 255

def flatten(value, under):
    rgb, a = argb(value)
    return tuple(round(x * a + y * (1 - a)) for x, y in zip(rgb, under))

def wcag(fg, bg):
    lum = lambda rgb: sum(k * (c / 255 / 12.92 if c / 255 <= 0.04045 else ((c / 255 + 0.055) / 1.055) ** 2.4)
                          for k, c in zip((0.2126, 0.7152, 0.0722), rgb))
    hi, lo = sorted((lum(fg), lum(bg)), reverse=True)
    return (hi + 0.05) / (lo + 0.05)

def apca(fg, bg):
    """APCA-W3 0.0.98G-4g lightness contrast, as an absolute Lc."""
    y = lambda rgb: sum(k * (c / 255) ** 2.4 for k, c in zip((0.2126729, 0.7151522, 0.0721750), rgb))
    clamp = lambda v: v if v > 0.022 else v + (0.022 - v) ** 1.414
    txt, bg_ = clamp(y(fg)), clamp(y(bg))
    if abs(bg_ - txt) < 0.0005:
        return 0.0
    if bg_ > txt:
        sapc = (bg_ ** 0.56 - txt ** 0.57) * 1.14
        return 0.0 if sapc < 0.1 else (sapc - 0.027) * 100
    sapc = (bg_ ** 0.65 - txt ** 0.62) * 1.14
    return 0.0 if sapc > -0.1 else -(sapc + 0.027) * 100

def contrast_report(t):
    """(theme, fg, bg, ratio, lc, min_ratio, min_lc) for every pair; translucent backgrounds sit on NomiCanvas."""
    rows = []
    for theme, colours in t["themes"].items():
        canvas = argb(colours["NomiCanvas"])[0]
        for fg, bg, min_ratio, min_lc in t["contrast"]["pairs"]:
            back = flatten(colours[bg], canvas)
            front = flatten(colours[fg], back)
            rows.append((theme, fg, bg, wcag(front, back), apca(front, back), min_ratio, min_lc))
    return rows

def contrast_problems(t):
    return [f"{th}: {fg} on {bg} is {r:.2f}:1 and Lc {lc:.0f}, needs {mr}:1 and Lc {ml}"
            for th, fg, bg, r, lc, mr, ml in contrast_report(t) if r < mr or lc < ml]

def css_colour(value):
    v = to_hex(value).lstrip("#")
    if len(v) == 8:
        a, r, g, b = (int(v[i:i + 2], 16) for i in (0, 2, 4, 6))
        return f"rgba({r},{g},{b},{a / 255:.3f})"
    return "#" + v

def kebab(name):
    return re.sub(r"(?<!^)(?=[A-Z0-9])", "-", name.replace("Nomi", "", 1)).lower()

STEPS = 40

def spring(damping, response_ms):
    """Underdamped spring sampled into STEPS + 1 points: the mockup plays them with CSS linear(), the app with key frames."""
    w0 = 2 * math.pi / (response_ms / 1000)
    wd = w0 * math.sqrt(1 - damping ** 2)
    settle = math.log(500) / (damping * w0)
    points = []
    for i in range(STEPS + 1):
        t = settle * i / STEPS
        x = 1 - math.exp(-damping * w0 * t) * (math.cos(wd * t) + damping * w0 / wd * math.sin(wd * t))
        points.append(1.0 if i == STEPS else round(x, 4))
    return round(settle * 1000), points

def radii(t):
    return [(k, v) for k, v in t["radii"].items() if k != "comment"]

def theme_colours(t, theme):
    """The theme's Nomi colours plus the WinUI system brushes that reuse them."""
    colours = dict(t["themes"][theme])
    colours.update((k, colours[v]) for k, v in t["systemBrushes"].items() if k != "comment")
    return colours

def build_demo(t):
    """The demo with its colour and size variables copied from the tokens."""
    html = open(DEMO, encoding="utf-8").read()
    def block(text, selector, values):
        head = selector + "{"
        start = text.index("\n" + head) + 1 + len(head)
        end = text.index("}", start)
        body = text[start:end]
        for var, value in values.items():
            body, n = re.subn(rf"(?<![\w-]){re.escape(var)}:[^;}}]+", f"{var}:{value}", body)
            assert n == 1, f"{selector} has no {var}"
        return text[:start] + body + text[end:]
    demo = t["demo"]
    for theme, selector in (("Light", ".win"), ("Default", ".win.dark")):
        html = block(html, selector, {var: t["themes"][theme][key] for var, key in demo["colours"].items()})
    for name, tier in t["tiers"].items():
        html = block(html, f".win.{name.lower()}", {var: f"{tier[key]}px" for var, key in demo["tiers"].items()})
    return html

def build_css(t):
    out = ["/* Generated by design/tokens/build.py from tokens.json. Do not edit. */"]
    for theme, selector in (("Light", ":root"), ("Default", "[data-theme=dark]")):
        values = ";".join(f"--{kebab(k)}:{css_colour(v)}" for k, v in t["themes"][theme].items())
        out.append(f"{selector}{{{values}}}")
    keys = TIER_KEYS[1:]
    tiers = sorted(t["tiers"].items(), key=lambda kv: -kv[1]["minWidth"])
    for i, (name, tier) in enumerate(tiers):
        values = ";".join(f"--{k}:{tier[k]}px" for k in keys)
        if i == 0:
            out.append(f".shell{{{values}}}")
        else:
            out.append(f"@container win (max-width:{tiers[i - 1][1]['minWidth'] - 1}px){{.shell{{{values}}}}}")
    springs = []
    for name, s in t["springs"].items():
        ms, points = spring(s["dampingRatio"], s["responseMs"])
        curve = "linear(" + ",".join(f"{x:g}" for x in points) + ")"
        springs.append(f"--spring-{name.lower()}:{curve};--spring-{name.lower()}-ms:{ms}ms")
    p, r = t["press"], t["reveal"]
    springs.append(f"--press-small:{p['scaleSmall']};--press-large:{p['scaleLarge']};--press-large-from:{p['largeFrom']}px")
    springs.append(f"--reveal-offset:{r['offset']}px;--reveal-stagger:{r['staggerMs']}ms;--reveal-ms:{r['durationMs']}ms")
    e, g = t["lisiere"], t["light"]
    springs.append(f"--edge-w:{e['thickness']}px;--edge-glow:{e['glow']}px;--edge-breathe:{e['breatheMs']}ms;--edge-hold:{e['holdMs']}ms")
    springs.append(f"--light-r:{g['radius']}px;--light-a:{g['light']};--light-a-dark:{g['dark']}")
    springs.append(f"--daylight-dark:{t['daylight']['dark']}")
    springs.append(f"--beam-inner:{t['beam']['inner']};--beam-fade:{t['beam']['fadeMs']}ms")
    springs.append(";".join(f"--radius-{k.lower()}:{v}px" for k, v in radii(t)))
    out.append(":root{" + ";".join(springs) + "}")
    return "\n".join(out) + "\n"

def build_cs(t):
    lines = ["// Generated by design/tokens/build.py from design/tokens/tokens.json. Do not edit.",
             "namespace Nomi;", "", "public sealed record Spring(int DurationMs, float[] Curve);", "", "public sealed record Tier(string Name, double MinWidth, double Title, double Heading, double Body, double Small, double Label, double Figure, double Icon, double Pad, double Gap, double Radius, double Rail, double Aside, double Bar, bool RailLabels, bool AsideDocked);", "", "public sealed record DaylightStop(double At, byte R, byte G, byte B, float A);",
             "", "public static class Tokens", "{"]
    tiers = sorted(t["tiers"].items(), key=lambda kv: -kv[1]["minWidth"])
    for name, v in tiers:
        args = ", ".join(str(v[k]) for k in TIER_KEYS)
        lines.append(f"    public static readonly Tier {name} = new(\"{name}\", {args}, {str(v['railLabels']).lower()}, {str(v['asideDocked']).lower()});")
    lines.append("")
    lines.append("    public static Tier For(double width) => " + " : ".join(f"width >= {v['minWidth']} ? {n}" for n, v in tiers[:-1]) + f" : {tiers[-1][0]};")
    lines.append("")
    for name, s in t["springs"].items():
        ms, points = spring(s["dampingRatio"], s["responseMs"])
        lines.append(f"    public static readonly Spring {name}Spring = new({ms}, new[] {{ " + ", ".join(f"{x:g}f" for x in points) + " });")
    p, r = t["press"], t["reveal"]
    lines += ["", f"    public const float PressSmall = {p['scaleSmall']}f;", f"    public const float PressLarge = {p['scaleLarge']}f;",
              f"    public const double PressLargeFrom = {p['largeFrom']};", f"    public const float RevealOffset = {r['offset']}f;",
              f"    public const int RevealStaggerMs = {r['staggerMs']};", f"    public const int RevealMs = {r['durationMs']};", ""]
    e, g = t["lisiere"], t["light"]
    lines += [f"    public const double LisiereThickness = {e['thickness']};", f"    public const double LisiereGlow = {e['glow']};",
              f"    public const int LisiereBreatheMs = {e['breatheMs']};", f"    public const int LisiereHoldMs = {e['holdMs']};",
              f"    public const float LisiereThinking = {e['thinking']}f;", f"    public const float LisiereProposing = {e['proposing']}f;",
              f"    public const float LisiereVerified = {e['verified']}f;", f"    public const float LisiereError = {e['error']}f;",
              f"    public const float LightRadius = {g['radius']}f;", f"    public const float LightLight = {g['light']}f;", f"    public const float LightDark = {g['dark']}f;", ""]
    d = t["daylight"]
    stops = ", ".join(f"new({x['at']}, {', '.join(str(c) for c in oklch_rgb(x['colour']))}, {x['a']}f)" for x in d["stops"])
    lines += [f"    public static readonly DaylightStop[] Daylight = {{ {stops} }};", f"    public const float DaylightDark = {d['dark']}f;", ""]
    lines += [f"    public const double BeamInner = {t['beam']['inner']};", f"    public const int BeamFadeMs = {t['beam']['fadeMs']};", ""]
    lines += [f"    public const double Radius{k} = {v};" for k, v in radii(t)] + ["}"]
    return "\n".join(lines) + "\n"

def app_mismatches(t):
    xaml = open(APP, encoding="utf-8-sig").read()
    problems = [f"App.xaml NomiRadius{k} is not {v}" for k, v in radii(t)
                if f'<CornerRadius x:Key="NomiRadius{k}">{v}</CornerRadius>' not in xaml]
    for theme in t["themes"]:
        seg = xaml.split(f'<ResourceDictionary x:Key="{theme}">')[1].split("</ResourceDictionary>")[0]
        found = dict(re.findall(r'<SolidColorBrush x:Key="(\w+)" Color="(#[0-9A-Fa-f]+)"', seg))
        found.update(re.findall(r'<Color x:Key="(\w+)">(#[0-9A-Fa-f]+)<', seg))
        for key, value in theme_colours(t, theme).items():
            if found.get(key, "").upper() != to_hex(value):
                problems.append(f"{theme}.{key}: App.xaml has {found.get(key, 'nothing')}, tokens.json has {to_hex(value)}")
    return problems

def write_app(t):
    """Copy the theme colours into App.xaml, adding a brush for any new key."""
    xaml = open(APP, encoding="utf-8-sig").read()
    for theme in t["themes"]:
        colours = theme_colours(t, theme)
        head = f'<ResourceDictionary x:Key="{theme}">'
        start = xaml.index(head) + len(head)
        end = xaml.index("</ResourceDictionary>", start)
        seg = xaml[start:end]
        indent = re.search(r"\n([ \t]*)<SolidColorBrush", seg)[1]
        for key, value in colours.items():
            hex_value = to_hex(value)
            seg, n = re.subn(rf'(<SolidColorBrush x:Key="{key}" Color=")#[0-9A-Fa-f]+"', rf'\g<1>{hex_value}"', seg)
            if not n:
                seg, n = re.subn(rf'(<Color x:Key="{key}">)#[0-9A-Fa-f]+<', rf"\g<1>{hex_value}<", seg)
            if not n:
                tail = seg[len(seg.rstrip()):]
                seg = seg.rstrip() + f'\n{indent}<SolidColorBrush x:Key="{key}" Color="{hex_value}" />' + tail
        xaml = xaml[:start] + seg + xaml[end:]
    for k, v in radii(t):
        line = f'<CornerRadius x:Key="NomiRadius{k}">{v}</CornerRadius>'
        xaml, n = re.subn(rf'<CornerRadius x:Key="NomiRadius{k}">[^<]*</CornerRadius>', line, xaml)
        if not n:
            anchor = re.search(r'\n([ \t]*)<FontFamily x:Key="NomiMono">[^\n]*', xaml)
            xaml = xaml[:anchor.end()] + f"\n{anchor[1]}{line}" + xaml[anchor.end():]
    with open(APP, "w", encoding="utf-8-sig", newline="") as f:
        f.write(xaml)

def main():
    t = json.load(open(os.path.join(HERE, "tokens.json"), encoding="utf-8"))
    wanted = {CSS: build_css(t), CS: build_cs(t), DEMO: build_demo(t)}
    if "--check" in sys.argv:
        problems = [f"{os.path.relpath(p, ROOT)} is stale: run python design/tokens/build.py"
                    for p, text in wanted.items() if not os.path.exists(p) or open(p, encoding="utf-8").read() != text]
        problems += app_mismatches(t) + contrast_problems(t)
        for p in problems:
            print(p)
        sys.exit(1 if problems else 0)
    for p, text in wanted.items():
        with open(p, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)
    write_app(t)
    for line in contrast_problems(t):
        print("contrast:", line)
    print("wrote App.xaml,", ", ".join(os.path.relpath(p, ROOT) for p in wanted))

if __name__ == "__main__":
    main()
