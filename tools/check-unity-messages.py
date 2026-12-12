#!/usr/bin/env python3
"""Finds Unity message names declared with a signature Unity rejects.

Unity calls messages such as Start, Update or OnApplicationPause by name on MonoBehaviour and ScriptableObject
types. A method with the same name but other parameters (for example ``void Start(Slot slot)``) makes Unity log
"Script error (Type): Start() can not take parameters." on every domain reload. This script scans the C# sources
under Assets/Game (or the paths given), resolves which classes derive from a Unity object (directly or through
other classes of the scanned sources), and reports every such method whose parameters or return type are not an
allowed form. Static methods are reported too: a helper must not reuse a message name.

Standard library only; run with ``python3 -I tools/check-unity-messages.py``. Exits 1 when it finds anything.
The EditMode test UnityMessageSignatureTests checks the same table over the compiled assemblies.
"""
import os
import re
import sys

# Message name -> allowed parameter type lists (type names as written, namespace prefixes stripped).
NO_ARGS = [[]]
MESSAGES = {}
for _name in (
    "Awake Start Update LateUpdate FixedUpdate OnEnable OnDisable OnDestroy OnValidate Reset OnGUI "
    "OnApplicationQuit OnBecameVisible OnBecameInvisible OnTransformParentChanged OnTransformChildrenChanged "
    "OnBeforeTransformParentChanged OnRectTransformDimensionsChange OnCanvasGroupChanged OnCanvasHierarchyChanged "
    "OnDidApplyAnimationProperties OnDrawGizmos OnDrawGizmosSelected OnPreCull OnPreRender OnPostRender "
    "OnRenderObject OnWillRenderObject OnAnimatorMove OnMouseDown OnMouseUp OnMouseUpAsButton OnMouseEnter "
    "OnMouseExit OnMouseOver OnMouseDrag OnParticleTrigger OnParticleSystemStopped OnParticleUpdateJobScheduled "
    "OnServerInitialized OnConnectedToServer"
).split():
    MESSAGES[_name] = NO_ARGS
MESSAGES.update({
    "OnApplicationPause": [["bool"]],
    "OnApplicationFocus": [["bool"]],
    "OnAnimatorIK": [["int"]],
    "OnAudioFilterRead": [["float[]", "int"]],
    "OnRenderImage": [["RenderTexture", "RenderTexture"]],
    "OnControllerColliderHit": [["ControllerColliderHit"]],
    "OnJointBreak": [["float"]],
    "OnJointBreak2D": [["Joint2D"]],
    "OnParticleCollision": [["GameObject"]],
})
for _suffix, _arg in (("", "Collider"), ("2D", "Collider2D")):
    for _phase in ("Enter", "Exit", "Stay"):
        MESSAGES["OnTrigger" + _phase + _suffix] = [[_arg]]
for _suffix, _arg in (("", "Collision"), ("2D", "Collision2D")):
    for _phase in ("Enter", "Exit", "Stay"):
        MESSAGES["OnCollision" + _phase + _suffix] = [[_arg], []]

# Messages that must return void; the others may also be coroutines (IEnumerator).
VOID_ONLY = set(
    "Awake Update LateUpdate FixedUpdate OnEnable OnDisable OnDestroy OnValidate Reset OnGUI OnApplicationQuit "
    "OnDrawGizmos OnDrawGizmosSelected OnRenderImage OnAudioFilterRead OnAnimatorIK OnAnimatorMove "
    "OnRectTransformDimensionsChange OnTransformParentChanged OnTransformChildrenChanged".split()
)

# Unity (and UnityEditor / uGUI) types that receive messages; local classes deriving from them are found transitively.
UNITY_BASES = set(
    "MonoBehaviour ScriptableObject Editor EditorWindow ScriptableWizard StateMachineBehaviour UIBehaviour Graphic "
    "MaskableGraphic Image RawImage Text Selectable Button Toggle Slider Scrollbar Dropdown InputField ScrollRect "
    "Mask RectMask2D LayoutGroup HorizontalOrVerticalLayoutGroup HorizontalLayoutGroup VerticalLayoutGroup "
    "GridLayoutGroup ContentSizeFitter AspectRatioFitter LayoutElement CanvasScaler GraphicRaycaster BaseRaycaster "
    "PhysicsRaycaster Physics2DRaycaster BaseMeshEffect Shadow Outline PositionAsUV1 EventTrigger EventSystem "
    "BaseInputModule PointerInputModule StandaloneInputModule InputSystemUIInputModule PlayableAsset "
    "ScriptedImporter AssetPostprocessor ScriptableRendererFeature ScriptableRendererData".split()
)

CLASS_RE = re.compile(
    r"\b(?:class|struct|record|interface)\s+([A-Za-z_]\w*)\s*(?:<[^>{;]*>)?\s*(?::\s*([^{;]+?))?\s*(?:where\b[^{]*)?\{"
)
METHOD_RE = re.compile(
    r"(?:^|[;{}\]\s])((?:(?:public|private|protected|internal|static|virtual|override|sealed|new|async|unsafe|extern)\s+)*)"
    r"([A-Za-z_][\w.]*(?:<[^<>()]*>)?(?:\[\])?)\s+([A-Za-z_]\w*)\s*\(([^()]*)\)\s*(?=\{|=>|;|where\b)"
)


def strip_code(text):
    """Blanks comments, strings and chars (keeps line breaks and length) so braces and names can be read."""
    out = []
    i, n = 0, len(text)
    while i < n:
        c = text[i]
        nxt = text[i + 1] if i + 1 < n else ""
        if c == "/" and nxt == "/":
            j = text.find("\n", i)
            j = n if j < 0 else j
            out.append(" " * (j - i))
            i = j
        elif c == "/" and nxt == "*":
            j = text.find("*/", i + 2)
            j = n if j < 0 else j + 2
            out.append(re.sub(r"[^\n]", " ", text[i:j]))
            i = j
        elif c == '"' or (c in "@$" and nxt == '"') or (c in "@$" and nxt in "@$" and i + 2 < n and text[i + 2] == '"'):
            start = i
            verbatim = False
            while text[i] != '"':
                verbatim = verbatim or text[i] == "@"
                i += 1
            i += 1
            while i < n:
                if verbatim and text[i] == '"' and i + 1 < n and text[i + 1] == '"':
                    i += 2
                    continue
                if not verbatim and text[i] == "\\":
                    i += 2
                    continue
                if text[i] == '"':
                    i += 1
                    break
                i += 1
            out.append(re.sub(r"[^\n]", " ", text[start:i]))
        elif c == "'":
            j = i + 1
            while j < n and text[j] != "'":
                j += 2 if text[j] == "\\" else 1
            j = min(n, j + 1)
            out.append(" " * (j - i))
            i = j
        else:
            out.append(c)
            i += 1
    return "".join(out)


def short_type(name):
    name = re.sub(r"\s+", "", name)
    name = re.sub(r"<.*>", "", name)
    return name.split(".")[-1]


def param_types(params):
    params = params.strip()
    if not params:
        return []
    types = []
    depth = 0
    current = ""
    for ch in params:
        if ch in "<[":
            depth += 1
        elif ch in ">]":
            depth -= 1
        if ch == "," and depth == 0:
            types.append(current)
            current = ""
        else:
            current += ch
    types.append(current)
    result = []
    for part in types:
        part = re.sub(r"\[[A-Za-z_][^\]]*\]", " ", part)  # attributes
        part = part.split("=")[0].strip()
        part = re.sub(r"^(?:ref|out|in|params|this)\s+", "", part)
        tokens = part.rsplit(None, 1)
        result.append(short_type(tokens[0]) if len(tokens) == 2 else short_type(part))
    return result


def scan_file(path):
    """Classes (name, bases, body span) and message-named methods with their enclosing class, from one file."""
    with open(path, encoding="utf-8-sig") as handle:
        raw = handle.read()
    code = strip_code(raw)
    classes = []
    for match in CLASS_RE.finditer(code):
        open_at = match.end() - 1
        depth = 0
        close_at = len(code)
        for k in range(open_at, len(code)):
            if code[k] == "{":
                depth += 1
            elif code[k] == "}":
                depth -= 1
                if depth == 0:
                    close_at = k
                    break
        bases = []
        if match.group(2):
            bases = [short_type(b) for b in re.split(r",(?![^<]*>)", match.group(2)) if b.strip()]
        classes.append((match.group(1), bases, open_at, close_at))
    methods = []
    for match in METHOD_RE.finditer(code):
        name = match.group(3)
        if name not in MESSAGES:
            continue
        modifiers = match.group(1).split()
        return_type = short_type(match.group(2))
        if return_type in ("new", "return", "await", "else", "throw", "yield", "class", "using"):
            continue
        at = match.start(3)
        owner = None
        for cls in classes:
            if cls[2] < at < cls[3] and (owner is None or cls[2] > owner[2]):
                owner = cls
        if owner is None:
            continue
        # A method declared inside another method's body (a local function) is not a message.
        line = raw.count("\n", 0, at) + 1
        methods.append((owner[0], name, return_type, param_types(match.group(4)), "static" in modifiers, line))
    return classes, methods


def unity_types(all_classes):
    bases = {}
    for name, base_list, _, _ in all_classes:
        bases.setdefault(name, set()).update(base_list)
    known = {}

    def resolve(name, seen):
        if name in known:
            return known[name]
        if name in UNITY_BASES:
            return True
        if name in seen or name not in bases:
            return False
        seen.add(name)
        result = any(resolve(b, seen) for b in bases[name])
        known[name] = result
        return result

    return {name for name in bases if resolve(name, set())}


def findings(paths):
    files = []
    for root in paths:
        if os.path.isfile(root):
            files.append(root)
            continue
        for folder, dirs, names in os.walk(root):
            dirs[:] = sorted(d for d in dirs if not d.startswith("."))
            files.extend(os.path.join(folder, n) for n in sorted(names) if n.endswith(".cs"))
    scanned = [(path, scan_file(path)) for path in files]
    all_classes = [cls for _, (classes, _) in scanned for cls in classes]
    unity = unity_types(all_classes)
    result = []
    for path, (_, methods) in scanned:
        for owner, name, return_type, types, static, line in methods:
            if owner not in unity:
                continue
            problems = []
            if static:
                problems.append("is static")
            if types not in MESSAGES[name]:
                allowed = " or ".join("(" + ", ".join(sig) + ")" for sig in MESSAGES[name])
                problems.append("takes (" + ", ".join(types) + "), Unity expects " + allowed)
            if return_type != "void" and (name in VOID_ONLY or return_type != "IEnumerator"):
                problems.append("returns " + return_type)
            if problems:
                result.append("%s:%d: %s.%s %s" % (path, line, owner, name, "; ".join(problems)))
    return result


def main(argv):
    repo = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    paths = argv[1:] or [os.path.join(repo, "Assets", "Game")]
    found = findings(paths)
    for line in found:
        print(line)
    print("check-unity-messages: %d finding(s)" % len(found))
    return 1 if found else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
