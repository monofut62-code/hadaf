"""Writes the 20 fictional clubs: data/teams/clubs.json, and their club and player names in data/loc/{en,ar}.json.

Original Hadaf data, made from syllables and tables in this file; no real club or player. Seeded: the same file comes
out every time. The club and player names of the M2 line-ups (atlas, wadi) are kept as they are.
Usage: python -I tools/data/make_clubs.py      (sim/Hadaf.Simulation.Tests/ClubTests.cs checks the result)
"""
import json, pathlib, random, re

ROOT = pathlib.Path(__file__).resolve().parents[2]
SEED = 20261215
MAX_NAME = 9                                     # the shirt has nine letters

# ---- player names: start + end, written side by side in both scripts
STYLES = {
    "maghreb": ([("Ham", "حم"), ("Zou", "زو"), ("Bel", "بل"), ("Ra", "را"), ("Taz", "تاز"), ("Sa", "سا"), ("Kar", "كر"),
                 ("Mes", "مس"), ("Dja", "جا"), ("Lah", "لح"), ("Nou", "نو"), ("Gha", "غا"), ("Fer", "فر"), ("Chi", "شي")],
                [("douni", "دوني"), ("mari", "ماري"), ("ziri", "زيري"), ("kadi", "قادي"), ("rouni", "روني"), ("bali", "بالي"),
                 ("safi", "صافي"), ("chouk", "شوك"), ("tari", "طاري"), ("nas", "ناس"), ("louti", "لوطي"), ("wadi", "وادي")]),
    "iberia": ([("Cor", "كور"), ("Vel", "فيل"), ("Lo", "لو"), ("Qui", "كي"), ("Mar", "مار"), ("Al", "أل"), ("Es", "إس"),
                ("Te", "تي"), ("Bra", "برا"), ("Sil", "سيل"), ("Ca", "كا"), ("Ro", "رو"), ("Du", "دو"), ("Ni", "ني")],
               [("vante", "فانتي"), ("rago", "راغو"), ("dero", "ديرو"), ("nelli", "نيلي"), ("tessa", "تيسا"), ("mondo", "موندو"),
                ("zano", "زانو"), ("varro", "فارو"), ("scani", "سكاني"), ("bresi", "بريزي"), ("trado", "ترادو"), ("lino", "لينو")]),
    "north": ([("Dar", "دار"), ("Vor", "فور"), ("Kas", "كاس"), ("Mil", "ميل"), ("Brad", "براد"), ("Ost", "أوست"), ("Rad", "راد"),
               ("Zel", "زيل"), ("Tor", "تور"), ("Hal", "هال"), ("Lin", "لين"), ("Stav", "ستاف"), ("Grim", "غريم"), ("Jor", "يور")],
              [("ovik", "وفيك"), ("enko", "ينكو"), ("anov", "انوف"), ("stad", "ستاد"), ("gren", "غرين"), ("vin", "فين"),
               ("mark", "مارك"), ("dal", "دال"), ("lund", "لوند"), ("eski", "يسكي"), ("nar", "نار"), ("berg", "بيرغ")]),
    "west": ([("Oka", "أوكا"), ("Nko", "نكو"), ("Ade", "أدي"), ("Ma", "ما"), ("Bou", "بو"), ("Dia", "ديا"), ("Ko", "كو"),
              ("Sei", "سي"), ("Tou", "تو"), ("Eke", "إيكي"), ("Wa", "وا"), ("Ne", "ني"), ("Ya", "يا"), ("Abi", "أبي")],
             [("ndu", "ندو"), ("mbara", "مبارا"), ("lonu", "لونو"), ("kore", "كوري"), ("sanga", "سانغا"), ("diro", "ديرو"),
              ("beyo", "بيو"), ("reni", "ريني"), ("tola", "تولا"), ("wanu", "وانو"), ("maro", "مارو"), ("teki", "تيكي")]),
    "gaul": ([("Que", "كي"), ("Mou", "مو"), ("Var", "فار"), ("Des", "ديس"), ("La", "لا"), ("Cha", "شا"), ("Gau", "غو"),
              ("Re", "ري"), ("Per", "بير"), ("Bel", "بيل"), ("Mon", "مون"), ("Ar", "أر"), ("Fau", "فو"), ("Ser", "سير")],
             [("nard", "نار"), ("rel", "ريل"), ("sel", "سيل"), ("tier", "تييه"), ("mont", "مون"), ("vin", "فان"),
              ("dier", "دييه"), ("lac", "لاك"), ("rand", "ران"), ("champ", "شان"), ("bault", "بو"), ("gny", "نيي")]),
}
# Well-known footballers' names that the syllables could build, or come close to.
BLOCKED = {s.lower() for s in """Adebayo Rabiot Varane Saliba Saibari Maguire Martial Tierney Marquinhos Silva Rodri Torres Lindgren Lundgren
Halland Haaland Milner Milenkovic Radovic Belmadi Ferwadi Mahrez Ziyech Hakimi Mane Salah Kone Diakite Toure Yaya Bernard Renard Perrin Perrier
Monnier Laurel Morel Sabali Kadri Karimi Samari Zelensky Zelenko Maradona Romario Cavani Dybala Rolando Ronaldo Roberto Carlos Casillas Alvaro
Estrada Tevez Milito Aldero Dudero Nilino Calino Stadler Bradberg Dalberg Torberg Lindberg Halberg Milberg Lindal Adeyemi Okaka Okafor Neteki
Desailly Deschamps Laudrup Seydou Boufal Boumaro Nouri Saadi Beldouni Marlino Casemiro Marcelo Modric Kante Pogba Mbappe Zidane Henry Benzema
Reus Muller Neuer Kroos Messi Neymar Vinicius Xavi Iniesta Puyol Ramos Pique Buffon Pirlo Totti Baggio Maldini Milmark Laporte Hamsik
Lozano Gautier Deschamp Lamont Milanov Adetola Monnard Arnard Sernard Linnar Cavante Camondo Yandu Radenko Halvin Torenko""".split()}
# The same for names that only came up with the clubs added later: taken out when drawn, so earlier squads keep theirs.
BLOCKED_LATER = {"hamrouni", "milnar", "lingren", "marzano", "alzano", "cadero"}

# ---- clubs. Kit: pattern, shirt, second (pattern) colour, trim, shorts, socks.
W, K = "F0F0EC", "16181C"
def kit(pattern, shirt, second, trim, shorts, socks): return dict(pattern=pattern, shirt=shirt, second=second, trim=trim, shorts=shorts, socks=socks)
def plain(shirt, trim, shorts, socks=None): return kit("plain", shirt, trim, trim, shorts, socks or shirt)
WHITE = lambda c: plain(W, c, W)

CLUBS = [  # id, en, ar, strength (added to every attribute), formation, name styles, kits (home, away, third)
    ("atlas_athletic", "Atlas Athletic", "أطلس الرياضي", 3, "4-4-2", ("maghreb", "iberia"),
     [plain("163A96", W, W), WHITE("163A96"), plain("F2C230", "163A96", "163A96")]),
    ("wadi_rovers", "Wadi Rovers", "وادي روفرز", 1, "4-3-3", ("maghreb", "west"),
     [plain("EEEEE8", "961828", "961828"), plain("961828", W, W), plain("1E8FA8", W, "14304A")]),
    ("port_selmira", "Port Selmira", "بورت سلميرا", 5, "4-3-3", ("iberia", "west"),
     [kit("stripes", "5BB3E4", W, "14304A", "14304A", W), plain("14224A", "5BB3E4", "14224A"), plain("F07A28", "14224A", "14224A")]),
    ("qasr_united", "Qasr United", "قصر يونايتد", 6, "4-2-3-1", ("maghreb", "gaul"),
     [plain("F2C230", K, K), plain(K, "F2C230", K), WHITE("B08A10")]),
    ("dunehaven", "Dunehaven", "دونهافن", -2, "5-3-2", ("north", "gaul"),
     [kit("hoops", "E8641E", "3A1C10", W, "3A1C10", "E8641E"), WHITE("E8641E"), plain("1E3F9C", "F6C9A0", "1E3F9C")]),
    ("montevar_city", "Montevar City", "مونتيفار سيتي", 7, "4-3-3", ("iberia", "gaul"),
     [kit("halves", "C81E2D", "14224A", W, "14224A", "14224A"), WHITE("C81E2D"), plain("F2D64A", "14224A", "14224A")]),
    ("olive_coast", "Olive Coast", "ساحل الزيتون", -1, "4-4-2", ("maghreb", "iberia"),
     [kit("sash", "0E5A34", W, W, W, "0E5A34"), WHITE("0E5A34"), plain("6A1B4D", "F2C4D4", "6A1B4D")]),
    ("kestrel_town", "Kestrel Town", "كستريل تاون", -4, "4-4-2", ("north",),
     [plain("6E1530", "8CCBEE", "8CCBEE", "6E1530"), plain("8CCBEE", "6E1530", "6E1530"), plain("F3EBC0", "6E1530", "6E1530")]),
    ("azmira_sporting", "Azmira Sporting", "أزميرا سبورتينغ", 2, "3-5-2", ("iberia", "maghreb"),
     [kit("stripes", "128048", W, K, K, "128048"), plain("2A1E5C", "8CE0B0", "2A1E5C"), plain("F59AB0", K, K)]),
    ("nordhaven", "Nordhaven", "نوردهافن", 4, "4-2-3-1", ("north",),
     [kit("band", "1A1C24", "7FD6F0", "7FD6F0", "1A1C24", "1A1C24"), plain("7FD6F0", "1A1C24", "1A1C24"), WHITE("1A1C24")]),
    ("tamarind", "Tamarind", "تمارند", 0, "4-3-3", ("west", "gaul"),
     [plain("5B2A86", "F2D64A", "5B2A86"), plain("F2D64A", "5B2A86", "5B2A86"), WHITE("5B2A86")]),
    ("velmora", "Velmora", "فيلمورا", 3, "4-2-3-1", ("iberia",),
     [kit("sash", W, "D3202E", "D3202E", K, W), plain(K, "D3202E", K), plain("3D7BD9", W, W)]),
    ("ashforge", "Ashforge", "آشفورج", -3, "5-3-2", ("north", "gaul"),
     [kit("band", "4A4F58", "F58A1E", "F58A1E", "23262C", "4A4F58"), plain("F58A1E", "23262C", "23262C"), WHITE("F58A1E")]),
    ("lagune_royale", "Lagune Royale", "لاغون رويال", 5, "3-5-2", ("gaul", "west"),
     [plain("12A5A0", W, W), plain("10303C", "12E0D0", "10303C"), plain("F6E7B2", "10303C", "10303C")]),
    ("zarqan_stars", "Zarqan Stars", "نجوم زرقان", 0, "4-4-2", ("maghreb",),
     [plain("D3202E", W, W), WHITE("D3202E"), plain("20242C", "D3202E", "20242C")]),
    ("harrowmere", "Harrowmere", "هارومير", -5, "5-3-2", ("north", "iberia"),
     [kit("stripes", "1B2C5E", "F0C419", W, "1B2C5E", "1B2C5E"), WHITE("1B2C5E"), plain("C23B22", W, W)]),
    # M5 P6: a league can hold 20. New clubs go at the end, so the squads above stay as they are.
    ("brackwater", "Brackwater", "براكووتر", -2, "4-2-3-1", ("north", "west"),
     [plain("F08FB4", K, K), plain("1C2340", "F08FB4", "1C2340"), WHITE("F08FB4")]),
    ("calderosa", "Calderosa", "كالديروسا", 2, "4-4-2", ("iberia",),
     [kit("hoops", "B5202A", "F2C230", "F2C230", "B5202A", "B5202A"), WHITE("B5202A"), plain("1F2A30", "F2C230", "1F2A30")]),
    ("saffron_bay", "Saffron Bay", "خليج الزعفران", 1, "4-3-3", ("maghreb", "gaul"),
     [kit("halves", "F2A81E", "1E4FA8", W, "1E4FA8", "F2A81E"), WHITE("1E4FA8"), plain("3A1238", "F2A81E", "3A1238")]),
    ("sandrova", "Sandrova", "ساندروفا", -3, "3-5-2", ("north", "iberia"),
     [kit("band", "C9D6DE", "2F5D50", "2F5D50", "2F5D50", "C9D6DE"), plain("3B7A66", "F0F0EC", "2F5D50"), plain("E0662A", W, W)]),
]

ATTRS = ["acceleration", "sprintSpeed", "agility", "balance", "ballControl", "shortPassing", "longPassing", "finishing", "shotPower", "standingTackle", "slidingTackle"]
# Centred on the M2 line-ups, which the AI-vs-AI acceptance ranges were measured with.
BASE = {"GK": [47, 45, 52, 52, 37, 47, 55, 12, 57, 17, 15], "DF": [63, 67, 59, 65, 59, 65, 61, 34, 61, 75, 73],
        "MF": [69, 69, 73, 71, 75, 77, 73, 59, 69, 59, 54], "FW": [78, 80, 76, 68, 75, 66, 56, 77, 76, 33, 28]}
BENCH = ["GK", "DF", "MF", "FW", "DF", "MF", "MF", "DF", "FW", "DF", "MF", "GK"]        # numbers 12 to 23


def main():
    rnd = random.Random(SEED)
    formations = json.loads((ROOT / "data/teams/formations.json").read_text(encoding="utf-8"))["formations"]
    loc = {l: json.loads((ROOT / f"data/loc/{l}.json").read_text(encoding="utf-8"))["strings"] for l in ("en", "ar")}
    kept = [f"player.{c}.{n:02d}" for c in ("atlas", "wadi") for n in range(1, 12)]
    names = {l: {k: loc[l][k] for k in kept} for l in loc}
    used = {l: {v.lower() for v in names[l].values()} for l in loc}

    pools = {}
    for style, (starts, ends) in STYLES.items():
        pools[style] = [(a + b, x + y) for a, x in starts for b, y in ends if len(a + b) <= MAX_NAME and (a + b).lower() not in BLOCKED]
        rnd.shuffle(pools[style])

    def new_name(styles):
        for style in rnd.sample(styles, len(styles)) + [s for s in STYLES if s not in styles]:
            while pools[style]:
                en, ar = pools[style].pop()
                if en.lower() in used["en"] | BLOCKED_LATER or ar in used["ar"]: continue
                used["en"].add(en.lower()); used["ar"].add(ar)
                return en, ar
        raise SystemExit("out of names")

    clubs = []
    for cid, en, ar, strength, formation, styles, kits in CLUBS:
        names["en"][f"club.{cid}"], names["ar"][f"club.{cid}"] = en, ar
        prefix = cid.split("_")[0] if cid in ("atlas_athletic", "wadi_rovers") else cid
        roles = [slot[2] for slot in formations[formation]] + BENCH
        players = []
        for i, role in enumerate(roles):
            key = f"player.{prefix}.{i + 1:02d}"
            if key not in names["en"]: names["en"][key], names["ar"][key] = new_name(list(styles))
            form = strength + round(rnd.gauss(0, 2.2)) - (4 if i >= 11 else 0)           # how good; the bench is weaker
            values = [max(5, min(95, b + form + round(rnd.gauss(0, 3)))) for b in BASE[role]]
            players.append(dict(number=i + 1, role=role, name=key, attr=dict(zip(ATTRS, values))))
        clubs.append(dict(id=cid, name=f"club.{cid}", formation=formation, kits=kits, players=players))

    one = lambda o: json.dumps(o, ensure_ascii=False)
    out = ['{', '  "_note": "Fictional clubs, written by tools/data/make_clubs.py (seeded); do not edit by hand. Players 1 to 11 start, in the order of the formation\'s slots.",', '  "clubs": [']
    for n, c in enumerate(clubs):
        out += ['    {', f'      "id": {one(c["id"])}, "name": {one(c["name"])}, "formation": {one(c["formation"])},', '      "kits": [']
        out += [f'        {one(k)}{"," if i < 2 else ""}' for i, k in enumerate(c["kits"])] + ['      ],', '      "players": [']
        out += [f'        {one(p)}{"," if i < 22 else ""}' for i, p in enumerate(c["players"])] + ['      ]', '    }' + ("," if n < len(clubs) - 1 else "")]
    out += ['  ]', '}']
    (ROOT / "data/teams/clubs.json").write_text("\n".join(out) + "\n", encoding="utf-8", newline="\n")

    # String tables: replace this script's own lines (club.*, player.*) where the first of them stands; the rest is untouched.
    for l in loc:
        path = ROOT / f"data/loc/{l}.json"
        raw = path.read_bytes().decode("utf-8"); nl = "\r\n" if "\r\n" in raw else "\n"
        lines = raw.split(nl)
        mine = [i for i, s in enumerate(lines) if re.match(r'\s*"(club|player)\.', s)]
        new = [f'    {one(k)}: {one(v)},' for k, v in sorted(names[l].items())]
        lines = [s for i, s in enumerate(lines) if i < mine[0]] + new + [s for i, s in enumerate(lines) if i > mine[0] and i not in set(mine)]
        text = nl.join(lines); json.loads(text)
        path.write_bytes(text.encode("utf-8"))
    print(f"{len(clubs)} clubs, {len(names['en']) - len(clubs)} players")


main()
