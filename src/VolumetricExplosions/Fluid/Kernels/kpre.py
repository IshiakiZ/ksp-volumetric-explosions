"""Tiny preprocessor pass for the kernel generator."""
import re


def resolve_conditionals(src, defines):
    """Evaluate #if / #ifdef / #ifndef / #elif / #else / #endif with the given defines, so that declarations living
    in different branches (for example the same sampler declared in two modes of one file) do not collide when the
    generator hoists them. Simple integer #defines met on the way are honoured too."""
    macros = {k: str(v) for k, v in defines.items()}
    out, stack = [], []                      # stack frames: [a branch was already taken, this branch is active]

    def truth(expr):
        e = re.sub(r"defined\s*\(?\s*(\w+)\s*\)?", lambda m: "1" if m.group(1) in macros else "0", expr)
        e = re.sub(r"\b[A-Za-z_]\w*\b", lambda m: macros.get(m.group(0), "0"), e)
        e = e.replace("&&", " and ").replace("||", " or ")
        e = re.sub(r"!(?!=)", " not ", e)
        return bool(eval(e, {"__builtins__": {}}, {}))

    for line in src.split("\n"):
        t = line.strip()
        active = all(f[1] for f in stack)
        m = re.match(r"#\s*(if|ifdef|ifndef|elif|else|endif)\b(.*)", t)
        if m:
            kind, rest = m.group(1), m.group(2).split("//")[0].strip()
            if kind in ("if", "ifdef", "ifndef"):
                val = truth(rest) if kind == "if" else ((rest in macros) == (kind == "ifdef"))
                stack.append([val, val])
            elif kind == "elif":
                f = stack[-1]
                val = (not f[0]) and truth(rest)
                f[1] = val
                f[0] = f[0] or val
            elif kind == "else":
                f = stack[-1]
                f[1] = not f[0]
                f[0] = True
            else:
                stack.pop()
            continue
        if active:
            dm = re.match(r"#\s*define\s+(\w+)\s+(-?\d+)\s*$", t)
            if dm:
                macros[dm.group(1)] = dm.group(2)
            out.append(line)
    return "\n".join(out)


def expand_repeats(src, defines=None):
    """#repeat NAME COUNT ... #endrepeat: the lines between are written COUNT times, with $NAME replaced by 0, 1, ...
    (Arrays of samplers do not port between the shading languages; this is plain text, the same for all of them.)
    (p177, 2026-12-08) COUNT is a number, or a name with a number in defines or in a "#define NAME number" line of the
    source (view.comp's NWIN: how many windows its program is written for), or FROM..TO, each a number or such a name:
    $NAME then runs from FROM to TO - 1, and the lines are not written at all where TO is not above FROM. "$ELSE " in
    the lines is left out the first time they are written and is "else " after it, for a chain of "if ... else if"
    however many times they are written."""
    def number(tok):
        if re.fullmatch(r"-?\d+", tok):
            return int(tok)
        if defines and tok in defines:
            return int(defines[tok])
        m = re.search(r"^[ \t]*#[ \t]*define[ \t]+" + re.escape(tok) + r"[ \t]+(-?\d+)[ \t]*$", src, re.M)
        if not m:
            raise ValueError("#repeat: no number for " + tok)
        return int(m.group(1))

    def expand(m):
        name, count, body = m.group(1), m.group(2), m.group(3)
        lo, hi = (number(count.split("..")[0]), number(count.split("..")[1])) if ".." in count else (0, number(count))
        return "".join(body.replace("$ELSE ", "" if i == lo else "else ").replace("$" + name, str(i)) for i in range(lo, hi))

    pat = re.compile(r"^[ \t]*#repeat[ \t]+(\w+)[ \t]+(\w+(?:\.\.\w+)?)[^\n]*\n(.*?)^[ \t]*#endrepeat[^\n]*$", re.M | re.S)
    return pat.sub(expand, src)
