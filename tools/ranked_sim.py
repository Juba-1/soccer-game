"""
محاكي موسم الرانك: يختبر قواعد النقاط على آلاف اللاعبين الافتراضيين قبل ما نطبقها.
الاستخدام: python3 tools/ranked_sim.py [--players 20000] [--days 90] [--seed 1]

كل لاعب له مهارة حقيقية (مخفية) ونشاط يومي مختلف. كل يوم يلعبون مباريات،
والمطابقة حسب نقاط الرانك (مثل فيفا: تلعب ضد ناس في مستواك الظاهر).
الفائز يتحدد بالمهارة الحقيقية + حظ (معادلة Elo). ونطبق قواعد docs/ranked-system.md بالضبط.
"""
import argparse
import math
import random
import statistics

# ---------- القواعد (نفس docs/ranked-system.md) ----------
DIVISION_SIZE = 80
TIERS = ["برونزي", "فضي", "ذهبي", "بلاتيني", "ماسي", "بطل"]   # كل مستوى 3 درجات
DIVISIONS_PER_TIER = 3
ELITE_START = len(TIERS) * DIVISIONS_PER_TIER * DIVISION_SIZE  # 1440 = النخبة
# نقاط الفوز والخسارة الأساسية لكل مستوى (فوق تحت = النخبة)
WIN = [25, 20, 20, 20, 20, 20]
LOSS = [5, 15, 20, 20, 20, 20]
FLOOR_TIERS = {1}             # الوصول للفضي = أرضية ما تنزل تحتها هذا الموسم
OPP_BONUS_PER_DIVISION = 2    # كل درجة فرق مع الخصم = ±2
OPP_BONUS_CAP = 10
ELITE_BASE = 20               # النخبة: 20 ± (فرق النقاط ÷ 25)، بين 10 و30
ELITE_DIV = 25
DECAY_DAYS = 7                # النخبة: بعد 7 أيام بدون لعب
DECAY_PER_DAY = 25
LEGEND_COUNT = 500
LEGEND_SHARE = 0.005           # أو 0.5% من لاعبي المنطقة النشطين، أيهم أقل
LEGEND_MIN_RP = 1200           # وأقل شي مستوى البطل
MATCH_WINDOW = 150            # المطابقة: خصم ضمن ±150 نقطة (يتوسع لو ما فيه)
PROVISIONAL_GAMES = 10        # مباريات التحديد: أول كم مباراة في الموسم
PROVISIONAL_MULT = 4          # نقاطها مضروبة في كذا (توصلك لمستواك بسرعة)


def tier_of(rp):
    if rp >= ELITE_START:
        return len(TIERS)  # النخبة
    return min(len(TIERS) - 1, int(rp // (DIVISIONS_PER_TIER * DIVISION_SIZE)))


def division_index(rp):
    return min(len(TIERS) * DIVISIONS_PER_TIER, int(rp // DIVISION_SIZE))


def tier_name(t):
    return TIERS[t] if t < len(TIERS) else "النخبة"


def points_change(my_rp, opp_rp, won, games_played=10**9):
    mult = PROVISIONAL_MULT if games_played < PROVISIONAL_GAMES else 1
    return mult * _base_change(my_rp, opp_rp, won)


def _base_change(my_rp, opp_rp, won):
    t = tier_of(my_rp)
    if t >= len(TIERS):  # النخبة: يعتمد على فرق النقاط مع الخصم (شبه Elo)، واضح ومكتوب
        diff = opp_rp - my_rp
        delta = ELITE_BASE + (diff / ELITE_DIV if won else -diff / ELITE_DIV)
        delta = max(10, min(30, delta))
        return round(delta) if won else -round(delta)
    div_diff = division_index(opp_rp) - division_index(my_rp)
    bonus = max(-OPP_BONUS_CAP, min(OPP_BONUS_CAP, div_diff * OPP_BONUS_PER_DIVISION))
    if won:
        return max(5, WIN[t] + bonus)
    return -max(0, LOSS[t] - bonus)


class Player:
    __slots__ = ("skill", "games_per_day", "rp", "floor", "games", "last_played", "tier_games")

    def __init__(self, rng):
        self.skill = rng.gauss(1500, 300)                    # مهارة حقيقية (Elo)
        self.games_per_day = max(0.0, rng.lognormvariate(0.6, 0.9))  # أغلب الناس قليل، وقلة كثير
        self.rp = 0
        self.floor = 0
        self.games = 0
        self.last_played = 0
        self.tier_games = {}


def win_prob(a, b):
    return 1 / (1 + 10 ** ((b - a) / 400))


SEASON_CARRY = 0.5              # بداية الموسم الجديد = نصف النقاط
SEASON_CARRY_CAP = 720          # وأعلى بداية = بلاتيني III


def new_season(players):
    for p in players:
        p.rp = min(SEASON_CARRY_CAP, int(p.rp * SEASON_CARRY))
        p.floor = 0
        p.games = 0
        p.tier_games = {}


def run(players_n, days, seed, verbose=True, seasons=1):
    rng = random.Random(seed)
    players = [Player(rng) for _ in range(players_n)]
    for _ in range(seasons - 1):
        _season(players, days, rng)
        new_season(players)
    cutoffs = _season(players, days, rng)
    return _report(players, cutoffs, players_n, days, verbose)


def _season(players, days, rng):
    cutoffs = []
    for day in range(1, days + 1):
        today = [p for p in players if rng.random() < min(1.0, p.games_per_day / 3 + 0.05)]
        rounds = max(1, int(statistics.mean(p.games_per_day for p in players) * 2))
        for _ in range(rounds):
            active = [p for p in today if rng.random() < min(1.0, p.games_per_day / rounds)]
            active.sort(key=lambda p: p.rp + rng.uniform(-MATCH_WINDOW, MATCH_WINDOW))
            for i in range(0, len(active) - 1, 2):
                a, b = active[i], active[i + 1]
                a_wins = rng.random() < win_prob(a.skill, b.skill)
                da = points_change(a.rp, b.rp, a_wins, a.games)
                db = points_change(b.rp, a.rp, not a_wins, b.games)
                for p, d in ((a, da), (b, db)):
                    p.rp = max(p.floor, p.rp + d)
                    t = tier_of(p.rp)
                    if t in FLOOR_TIERS:
                        p.floor = max(p.floor, t * DIVISIONS_PER_TIER * DIVISION_SIZE)
                    p.games += 1
                    p.last_played = day
                    if t not in p.tier_games:
                        p.tier_games[t] = p.games
        # تآكل النخبة للي ما يلعب
        for p in players:
            if p.rp > ELITE_START and day - p.last_played >= DECAY_DAYS:
                p.rp = max(ELITE_START, p.rp - DECAY_PER_DAY)
        ranked = sum(1 for p in players if p.games >= PROVISIONAL_GAMES)
        legend_n = max(1, min(LEGEND_COUNT, int(ranked * LEGEND_SHARE)))
        elite = sorted((p.rp for p in players if p.rp >= LEGEND_MIN_RP), reverse=True)
        cutoffs.append(elite[legend_n - 1] if len(elite) >= legend_n else None)
    return cutoffs


def _report(players, cutoffs, players_n, days, verbose):
    if not verbose:
        return players, cutoffs
    played = [p for p in players if p.games >= 20]
    print(f"لاعبين: {players_n}، أيام: {days}، لعبوا 20 مباراة أو أكثر: {len(played)}")
    print("\nتوزيع المستويات (للي لعبوا 20+):")
    for t in range(len(TIERS) + 1):
        n = sum(1 for p in played if tier_of(p.rp) == t)
        print(f"  {tier_name(t):8} {100 * n / len(played):5.1f}%")
    print(f"\nارتباط الرانك بالمهارة الحقيقية (1 = مثالي): {spearman([p.skill for p in played], [p.rp for p in played]):.3f}")

    # هل اللعب الكثير يرفعك بدون مهارة؟ نقارن لاعبين بمهارة متوسطة حسب عدد مبارياتهم
    mid = [p for p in played if 1400 <= p.skill <= 1600]
    mid.sort(key=lambda p: p.games)
    q = len(mid) // 4
    if q:
        low, high = mid[:q], mid[-q:]
        print("\nلاعبين بمهارة متوسطة (1400-1600):")
        print(f"  الأقل لعباً: متوسط {statistics.mean(p.games for p in low):.0f} مباراة ← رانك {tier_name(tier_of(statistics.median(p.rp for p in low)))} ({statistics.median(p.rp for p in low):.0f} نقطة)")
        print(f"  الأكثر لعباً: متوسط {statistics.mean(p.games for p in high):.0f} مباراة ← رانك {tier_name(tier_of(statistics.median(p.rp for p in high)))} ({statistics.median(p.rp for p in high):.0f} نقطة)")

    print("\nمتوسط عدد المباريات لأول وصول لكل مستوى (للي وصلوه):")
    for t in range(1, len(TIERS) + 1):
        g = [p.tier_games[t] for p in players if t in p.tier_games]
        if g:
            print(f"  {tier_name(t):8} {statistics.median(g):5.0f} مباراة ({100 * len(g) / players_n:.1f}% وصلوه)")

    print("\nحد الأسطورة (أفضل 500 أو 0.5%، أيهم أقل، ومن البطل وفوق) خلال الموسم:")
    for d in (1, 2, 3, 5, 7, 10, 14, 21, 30, 45, 60, 75, days):
        if d <= len(cutoffs):
            c = cutoffs[d - 1]
            print(f"  يوم {d:3}: {'البطل وفوق لسا ما فيه العدد المطلوب' if c is None else f'{c:.0f} نقطة'}")
    return players, cutoffs


def spearman(xs, ys):
    def ranks(v):
        order = sorted(range(len(v)), key=lambda i: v[i])
        r = [0] * len(v)
        for rank, i in enumerate(order):
            r[i] = rank
        return r
    rx, ry = ranks(xs), ranks(ys)
    mx, my = statistics.mean(rx), statistics.mean(ry)
    cov = sum((a - mx) * (b - my) for a, b in zip(rx, ry))
    return cov / math.sqrt(sum((a - mx) ** 2 for a in rx) * sum((b - my) ** 2 for b in ry))


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--players", type=int, default=20000)
    ap.add_argument("--days", type=int, default=90)
    ap.add_argument("--seed", type=int, default=1)
    ap.add_argument("--seasons", type=int, default=1, help="2 = نقيس الموسم الثاني (بعد النزول الجزئي)")
    a = ap.parse_args()
    run(a.players, a.days, a.seed, seasons=a.seasons)
