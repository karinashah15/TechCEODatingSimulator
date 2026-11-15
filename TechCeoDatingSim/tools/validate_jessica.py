#!/usr/bin/env python3
"""Standalone checker for Jessica's dialogue JSON. No Unity needed, standard library only.

Usage (from the TechCeoDatingSim folder):
    python tools/validate_jessica.py              checks the copy inside Assets/
    python tools/validate_jessica.py some.json    checks any file

Exit code 0 = every check passed, 1 = at least one problem.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_PATH = os.path.normpath(os.path.join(
    HERE, "..", "Assets", "Characters", "Jessica", "Resources", "Characters", "Jessica", "jessica_dialogue.json"))

EXPECTED_DELTA = {"GOOD": -1, "NEUTRAL": 0, "BAD": 2}
SPEAKERS = ("Jessica", "Guy")
OPTION_IDS = ["A", "B", "C", "D"]
VERDICTS = ("normal", "suspicious", "clears")
CATEGORIES = ("normal", "suspicious")
DRIVING_LICENSE_ID = "drivingLicense"
CONCEALED_CARRY_ID = "concealedCarryLicence"
GUN_ID = "gun"
PURSE_KINDS = ("DriversLicense", "Money", "Note", "Gum", "Lipstick", "HairTie", "Photo",
               "Gun", "Tampon", "DriversLicenseUS", "CarryLicense")


def objectives_of(data):
    objs = data.get("objectives")
    return objs if isinstance(objs, list) else []


def all_lines(data):
    """Yield (where, line) for every spoken line."""
    for i, obj in enumerate(objectives_of(data)):
        oid = obj.get("id", "objectives[%d]" % i)
        yield "%s opening" % oid, obj.get("opening")
        for j, opt in enumerate(obj.get("options") or []):
            label = "%s option %s" % (oid, opt.get("id", "[%d]" % j))
            yield label + " question", opt.get("question")
            yield label + " answer", opt.get("answer")


def purse_items(data):
    items = ((data.get("evidence") or {}).get("purse") or {}).get("items")
    return items if isinstance(items, list) else []


def items_by_id(data):
    return {item.get("id"): item for item in purse_items(data) if item.get("id")}


PHONE_APPS = ("Messages", "Instagram", "Email", "Calendar")
TEAM_PICTURES = ("rome", "vienna", "istanbul", "prague", "palermo", "lisbon", "geneva", "pool", "parents")
# shape -> number of numbers it takes (colour included); poly is 1 + 2n + 3
SHAPE_ARGS = {"grad": 8, "rect": 7, "circle": 6, "ellipse": 7, "ring": 7, "tri": 9, "arch": 7, "line": 8}


def phone_of(data):
    return (data.get("evidence") or {}).get("phone") or {}


def phone_entries(data):
    """Yield (section, entry) for every phone thread, Instagram thread, email, photo and note."""
    phone = phone_of(data)
    for key in ("threads", "instagram", "emails", "photos", "notes"):
        for entry in phone.get(key) or []:
            yield key, entry


# ---- checks: each returns a list of problems (empty = pass) ----

def check_character_id(data):
    if data.get("characterId") != "jessica":
        return ['characterId is %r, expected "jessica"' % data.get("characterId")]
    return []


def check_objectives(data):
    problems = []
    objs = objectives_of(data)
    if len(objs) != 6:
        problems.append("expected 6 objectives, found %d" % len(objs))
    for i, obj in enumerate(objs):
        oid = obj.get("id", "objectives[%d]" % i)
        ids = [opt.get("id") for opt in (obj.get("options") or [])]
        if len(ids) != 4:
            problems.append("%s has %d options, expected 4" % (oid, len(ids)))
        if len(set(ids)) != len(ids):
            problems.append("%s has duplicate option ids %s" % (oid, ids))
        if sorted(x for x in ids if isinstance(x, str)) != OPTION_IDS:
            problems.append("%s option ids are %s, expected A, B, C, D" % (oid, ids))
    return problems


def check_line_ids_unique(data):
    problems = []
    seen = {}
    for where, line in all_lines(data):
        line_id = (line or {}).get("lineId")
        if not line_id:
            problems.append("%s has no lineId" % where)
        elif line_id in seen:
            problems.append('lineId "%s" used by both %s and %s' % (line_id, seen[line_id], where))
        else:
            seen[line_id] = where
    return problems


def check_outcomes(data):
    problems = []
    for obj in objectives_of(data):
        for opt in obj.get("options") or []:
            where = "%s option %s" % (obj.get("id"), opt.get("id"))
            outcome = opt.get("outcome")
            if outcome not in EXPECTED_DELTA:
                problems.append("%s: outcome %r is not GOOD/NEUTRAL/BAD" % (where, outcome))
            elif opt.get("angerDelta") != EXPECTED_DELTA[outcome]:
                problems.append("%s: %s should have angerDelta %d, found %r"
                                % (where, outcome, EXPECTED_DELTA[outcome], opt.get("angerDelta")))
    return problems


def check_line_content(data):
    problems = []
    for where, line in all_lines(data):
        if not isinstance(line, dict):
            problems.append("%s is missing" % where)
            continue
        if line.get("speaker") not in SPEAKERS:
            problems.append("%s: speaker %r must be Jessica or Guy" % (where, line.get("speaker")))
        text = line.get("text")
        if not isinstance(text, str) or not text.strip():
            problems.append("%s: text is empty" % where)
        elif any(ord(c) > 126 for c in text):
            problems.append("%s: has characters the chat font can't show (use plain English letters)" % where)
    return problems


def check_licenses_match_profile(data):
    problems = []
    profile = data.get("profile") or {}
    by_id = items_by_id(data)
    for lid in (DRIVING_LICENSE_ID, CONCEALED_CARRY_ID):
        item = by_id.get(lid)
        if item is None or not isinstance(item.get("license"), dict):
            problems.append('purse item "%s" with a license block is missing' % lid)
            continue
        lic = item["license"]
        for field, profile_field in (("fullName", "name"), ("dateOfBirth", "dateOfBirth")):
            if lic.get(field) != profile.get(profile_field):
                problems.append("%s license.%s is %r but profile.%s is %r"
                                % (lid, field, lic.get(field), profile_field, profile.get(profile_field)))
    return problems


def check_hometown_red_herring(data):
    item = items_by_id(data).get(DRIVING_LICENSE_ID)
    if item is None:
        return ['purse item "%s" is missing' % DRIVING_LICENSE_ID]
    hometown = (item.get("license") or {}).get("hometown", "")
    origin = (data.get("profile") or {}).get("origin", "")
    origin_city = origin.split(",")[0].strip().lower()
    if origin_city and origin_city in str(hometown).lower():
        return ["driving licence hometown %r matches her origin %r; it is meant to differ (red herring)" % (hometown, origin)]
    if not item.get("clearedBy") and not item.get("explainedBy"):
        return ["driving licence hometown %r differs from %r but nothing explains it" % (hometown, origin)]
    return []


def check_red_herring_links(data):
    problems = []
    by_id = items_by_id(data)
    known = set(by_id)
    known |= {e.get("id") for _, e in phone_entries(data)}
    known |= {(line or {}).get("lineId") for _, line in all_lines(data)}
    for item in purse_items(data):
        iid = item.get("id")
        verdict = item.get("verdict")
        if verdict not in VERDICTS:
            problems.append("%s: verdict %r is not normal/suspicious/clears" % (iid, verdict))
        cleared_by = item.get("clearedBy")
        clears = item.get("clears")
        if cleared_by:
            other = by_id.get(cleared_by)
            if other is None:
                problems.append('%s: clearedBy "%s" does not exist' % (iid, cleared_by))
            elif other.get("clears") != iid:
                problems.append('%s is clearedBy "%s", but "%s" clears %r' % (iid, cleared_by, cleared_by, other.get("clears")))
        if clears:
            other = by_id.get(clears)
            if other is None:
                problems.append('%s: clears "%s" does not exist' % (iid, clears))
            elif other.get("clearedBy") != iid:
                problems.append('%s clears "%s", but "%s" is clearedBy %r' % (iid, clears, clears, other.get("clearedBy")))
        for ref in item.get("explainedBy") or []:
            if ref not in known:
                problems.append('%s: explainedBy "%s" is not a purse, phone or dialogue line id' % (iid, ref))
        if verdict == "suspicious" and not cleared_by and not item.get("explainedBy"):
            problems.append("%s is suspicious but nothing explains it (Jessica is innocent)" % iid)
    return problems


def check_licence_deeper_than_gun(data):
    by_id = items_by_id(data)
    gun, licence = by_id.get(GUN_ID), by_id.get(CONCEALED_CARRY_ID)
    if gun is None or licence is None:
        return ["gun or concealed carry licence is missing"]
    if not isinstance(gun.get("depth"), int) or not isinstance(licence.get("depth"), int):
        return ["gun and concealed carry licence need integer depths"]
    if licence["depth"] <= gun["depth"]:
        return ["concealed carry licence depth %d must be greater than gun depth %d" % (licence["depth"], gun["depth"])]
    tampons = [i for i in purse_items(data)
               if i.get("kind") == "Tampon" and gun["depth"] < (i.get("depth") or 0) < licence["depth"]]
    if len(tampons) != 4:
        return ["expected 4 tampons between the gun and the carry licence, found %d" % len(tampons)]
    return []


def check_purse_order_and_kinds(data):
    problems = []
    previous = None
    for item in purse_items(data):
        if item.get("kind") not in PURSE_KINDS:
            problems.append("%s: kind %r is not one of %s" % (item.get("id"), item.get("kind"), ", ".join(PURSE_KINDS)))
        depth = item.get("depth")
        if not isinstance(depth, int):
            problems.append("%s: depth must be a whole number" % item.get("id"))
        elif previous is not None and depth < previous:
            problems.append("%s: depth %d comes after depth %d; list items from the top of the purse down"
                            % (item.get("id"), depth, previous))
        else:
            previous = depth
    return problems


def check_item_ids_unique(data):
    problems = []
    seen = set()
    for item in purse_items(data):
        iid = item.get("id")
        if not iid:
            problems.append("a purse item has no id")
        elif iid in seen:
            problems.append('duplicate purse item id "%s"' % iid)
        seen.add(iid)
    return problems


def check_phone(data):
    problems = []
    seen = set()
    entries = list(phone_entries(data))
    if not entries:
        problems.append("the phone has no threads, emails or photos")
    for key, n in entries:
        nid = n.get("id")
        if not nid or nid in seen:
            problems.append("phone id %r is missing or duplicated" % nid)
        seen.add(nid)
        if n.get("category") not in CATEGORIES:
            problems.append("%s: category %r is not normal/suspicious" % (nid, n.get("category")))
        if not isinstance(n.get("redHerring"), bool):
            problems.append("%s: redHerring must be true or false" % nid)
        if n.get("redHerring") and not n.get("innocentExplanation"):
            problems.append("%s: red herrings need an innocentExplanation" % nid)
        if key in ("threads", "instagram"):
            if not n.get("contact") or not n.get("time"):
                problems.append("%s: threads need a contact and a time" % nid)
            messages = n.get("messages") or []
            if not messages or any(not (m.get("text") or "").strip() for m in messages):
                problems.append("%s: needs at least one message, and no empty ones" % nid)
        if key == "emails" and not all(n.get(f) for f in ("from", "subject", "time", "body")):
            problems.append("%s: emails need from, subject, time and body" % nid)
        if key == "photos" and not n.get("caption"):
            problems.append("%s: photos need a caption" % nid)
        if key == "photos" and n.get("scene") and n["scene"] not in TEAM_PICTURES:
            problems.append("%s: scene %r is not one of the team's pictures (%s)" % (nid, n["scene"], ", ".join(TEAM_PICTURES)))
        if key == "notes" and not (n.get("title") and n.get("body")):
            problems.append("%s: notes need a title and a body" % nid)
    return problems


def check_notifications(data):
    problems = []
    phone = phone_of(data)
    contacts = {t.get("contact") for t in phone.get("threads") or []}
    insta = {t.get("contact") for t in phone.get("instagram") or []}
    subjects = {e.get("subject") for e in phone.get("emails") or []}
    for n in phone.get("notifications") or []:
        title = n.get("title")
        if n.get("app") not in PHONE_APPS:
            problems.append("notification %r: app %r is not one of %s" % (title, n.get("app"), ", ".join(PHONE_APPS)))
            continue
        if not title or not n.get("text") or not n.get("time"):
            problems.append("notification %r: needs a title, text and time" % title)
        opens = n.get("opens") or ""
        if not opens or n["app"] == "Calendar":
            continue
        target = {"Messages": contacts, "Instagram": insta, "Email": subjects}[n["app"]]
        if opens not in target:
            problems.append("notification %r opens %r, but there is no such %s entry" % (title, opens, n["app"]))
    for e in phone.get("calendar") or []:
        if not (e.get("day") and e.get("title")):
            problems.append("calendar event %r needs a day and a title" % e.get("title"))
    for c in phone.get("contacts") or []:
        if not c.get("name"):
            problems.append("a contact has no name")
    return problems


def check_pictures(data):
    """Her own drawings use the team's PhonePictures shape language (see PhonePictures.cs)."""
    problems = []
    for p in phone_of(data).get("photos") or []:
        script = p.get("picture")
        if not script:
            continue
        for i, line in enumerate(script.split("\n")):
            parts = line.split()
            if not parts:
                continue
            shape, args = parts[0], parts[1:]
            try:
                nums = [float(a) for a in args]
            except ValueError:
                problems.append("%s line %d: %r has something that isn't a number" % (p.get("id"), i + 1, line))
                continue
            if shape == "poly":
                ok = nums and len(nums) == 1 + 2 * int(nums[0]) + 3
            elif shape in SHAPE_ARGS:
                ok = len(nums) == SHAPE_ARGS[shape]
            else:
                problems.append("%s line %d: unknown shape %r" % (p.get("id"), i + 1, shape))
                continue
            if not ok:
                problems.append("%s line %d: %r has the wrong number of values" % (p.get("id"), i + 1, line))
    return problems


def check_game_text(data):
    problems = []
    game = data.get("game") or {}
    for i, line in enumerate(game.get("orderLines") or []):
        if line.get("speaker") not in ("Waiter", "Jessica"):
            problems.append("orderLines[%d]: speaker %r must be Waiter or Jessica" % (i, line.get("speaker")))
        if not (line.get("text") or "").strip():
            problems.append("orderLines[%d]: text is empty" % i)
    texts = list(game.get("breakReactions") or []) + list(game.get("hitReactions") or [])
    texts += [game.get(k) or "" for k in ("exitLine", "purseCaughtLine", "phoneCaughtLine", "goodbye")]
    texts += [(l.get("text") or "") for l in game.get("orderLines") or []]
    for section in ("ending", "failure"):
        texts += [v for k, v in (game.get(section) or {}).items() if isinstance(v, str) and not k.startswith("_")]
    for t in texts:
        if any(ord(c) > 126 for c in t):
            problems.append("%r has characters the game font may not show (use plain English letters)" % t[:40])
    for key in ("hitReactions", "purseCaughtLine", "phoneCaughtLine", "goodbye", "orderLines"):
        if not game.get(key):
            problems.append("game.%s is missing (her own version of a team line)" % key)
    return problems


def check_phone_plain_letters(data):
    """The team's phone font only has plain English letters (no accents, no curly quotes)."""
    problems = []
    for _, n in phone_entries(data):
        texts = [n.get(f) or "" for f in ("contact", "time", "from", "subject", "body", "caption", "title")]
        texts += [(m.get("text") or "") for m in n.get("messages") or []]
        for t in texts:
            bad = sorted({c for c in t if ord(c) > 126})
            if bad:
                problems.append("%s: %r has characters the phone font can't show" % (n.get("id"), t[:40]))
    return problems


def check_phone_extras_plain_letters(data):
    problems = []
    phone = phone_of(data)
    rows = [(n.get("title"), [n.get(f) or "" for f in ("title", "text", "time", "opens")]) for n in phone.get("notifications") or []]
    rows += [(e.get("title"), [e.get(f) or "" for f in ("day", "time", "title", "place")]) for e in phone.get("calendar") or []]
    rows += [(c.get("name"), [c.get(f) or "" for f in ("name", "detail")]) for c in phone.get("contacts") or []]
    for name, texts in rows:
        for t in texts:
            if any(ord(c) > 126 for c in t):
                problems.append("%r: %r has characters the phone font can't show" % (name, t[:40]))
    return problems


def check_innocent(data):
    problems = []
    if data.get("isSpy") is not False:
        problems.append("isSpy should be false for Jessica")
    if ((data.get("evidence") or {}).get("purse") or {}).get("hasSign") is not False:
        problems.append("purse hasSign should be false (she is innocent)")
    for _, n in phone_entries(data):
        if n.get("category") == "suspicious":
            problems.append("%s is categorised suspicious, but nothing of hers is" % n.get("id"))
    return problems


CHECKS = [
    ("characterId is \"jessica\"", check_character_id),
    ("6 objectives, each with options A-D", check_objectives),
    ("every lineId is unique", check_line_ids_unique),
    ("outcomes valid and angerDelta matches (GOOD -1, NEUTRAL 0, BAD +2)", check_outcomes),
    ("every line has text, speaker Jessica or Guy, plain English letters", check_line_content),
    ("both licences' fullName and dateOfBirth match the profile", check_licenses_match_profile),
    ("driving licence hometown differs from where she grew up, and is explained", check_hometown_red_herring),
    ("every suspicious purse item has an innocent explanation that exists", check_red_herring_links),
    ("carry licence is buried under 4 tampons, deeper than the gun", check_licence_deeper_than_gun),
    ("purse kinds are valid and items are listed top to bottom", check_purse_order_and_kinds),
    ("purse item ids are unique", check_item_ids_unique),
    ("phone threads, emails and photos are well formed", check_phone),
    ("phone text uses only plain English letters", check_phone_plain_letters),
    ("home-screen notifications, calendar and contacts are plain English letters", check_phone_extras_plain_letters),
    ("every notification opens a thread, Instagram chat or email that exists", check_notifications),
    ("her drawn phone pictures use the team's shape format correctly", check_pictures),
    ("her own lines (order, caught, goodbye, reactions, newspaper) are present and plain", check_game_text),
    ("she is innocent: not a spy, no purse sign, nothing suspicious on the phone", check_innocent),
]


def main(argv):
    path = argv[1] if len(argv) > 1 else DEFAULT_PATH
    print("Checking %s" % path)
    try:
        with open(path, encoding="utf-8-sig") as f:
            data = json.load(f)
    except (OSError, ValueError) as e:
        print("[FAIL] JSON parses: %s" % e)
        return 1
    if not isinstance(data, dict):
        print("[FAIL] JSON parses: top level must be an object")
        return 1
    print("[PASS] JSON parses")

    failed = 0
    for name, check in CHECKS:
        try:
            problems = check(data)
        except Exception as e:  # a malformed file should report, not crash
            problems = ["check crashed: %r" % e]
        print("[%s] %s" % ("FAIL" if problems else "PASS", name))
        for p in problems:
            print("       - %s" % p)
        failed += 1 if problems else 0

    total = len(CHECKS) + 1
    print("\n%d/%d checks passed." % (total - failed, total))
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
