"""Synthetic tactical diagrams. No ROM or game assets needed."""
import unittest

from field import audit, similar, summary


def build(side, wing):
    rows = []
    for i, d in enumerate([580, 600, 621, 632, 650, 672, 715, 739, 762, 782, 801, 802]):
        carrying = i < 6
        score = [0, 0]
        score[side] = int(i == 11)
        x = 112 + d if side == 0 else 912 - d
        y = 196 + wing * (60 if carrying else 10)
        rows.append([45, 1, *score, side if carrying else -1, *([0]*36), x, y, 24])
    return rows


class FieldTests(unittest.TestCase):
    def test_only_field_opponents_and_a_settled_takeaway_cancel_a_visit(self):
        for side in (0, 1):
            rows = build(side, 0)
            for o in (11-side, 1-side):
                rows[2][5+3*o:8+3*o] = [rows[2][41] + (1-2*side)*40, 195, 0]
                result = audit(rows, side)
                self.assertEqual(result["finished"], [1, 0])
                self.assertEqual(result["converted"], [int(o < 10), 0])
            rows[5][4] = rows[6][4] = 1-side
            self.assertEqual(audit(rows, side)["converted"], [1, 0])
            rows[7][4] = 1-side
            result = audit(rows, side)
            self.assertEqual(result["tight"], [1, 0])
            self.assertEqual(result["finished"], [0, 0])
            self.assertEqual(result["converted"], [0, 0])

    def test_pressure_counts_once_and_stops_on_progress(self):
        def loss(side, advance):
            rows = build(side, 0)[:6]
            for i, row in enumerate(rows):
                row[41] = 443 + (advance if i >= 3 else 0)
                if side:
                    row[41] = 1024-row[41]
                for player, dx in ((side, 0), (1-side, 42), (3-side, 80)):
                    row[5+3*player:8+3*player] = [row[41]+dx, 190, 0]
            rows[4][4] = rows[5][4] = 1-side
            return audit(rows, side)
        for side in (0,1):
            self.assertEqual(loss(side, 0)["pressure"][0], 1)
            self.assertEqual(loss(side, 0)["lost"][0], 1)
            self.assertEqual(loss(side, 76)["lost"][0], 0)

    def test_reflection_applies_to_the_entire_approach(self):
        run = [[440, 60, 10], [530, 55, 17], [655, -35, 29]]
        mirror = [[x+10, -y, z+2] for x,y,z in run]
        self.assertTrue(similar(run, mirror))
        mirror[-1][1] *= -1
        self.assertFalse(similar(run, mirror))
        self.assertFalse(similar([], []))
        goal = dict(ours=True, family="wide", route="wide/carry/high", path=run)
        game = dict(goals=[goal, goal], score=[2, 0], entries=[1, 2], held=[3, 5], high=[2, 2])
        self.assertEqual(summary([game])["common"], dict(count=2, wins=0, matches=1, analysed=2, path=run))

    def test_scoring_side_and_both_wings_fold_together(self):
        for side in (0, 1):
            for wing in (-1, 1):
                rows = build(side, wing)
                result = audit(rows, side)
                self.assertEqual(result["entries"], [1, 0])
                self.assertEqual(result["held"], [5, 0])
                self.assertEqual(result["score"], [1, 0])
                self.assertEqual(result["goals"][0]["route"], "wide/carry/high")
                self.assertFalse(audit(rows, side ^ 1)["goals"][0]["ours"])

    def test_reset_and_dead_time(self):
        rows = build(0, 0)
        after = [r[:] for r in rows[:-1]]
        for r in after:
            r[2] = 1
        self.assertEqual(audit(rows + after, 0)["entries"], [1, 0])
        after[0][41:] = [512, 193, 0]
        self.assertEqual(audit(rows + after, 0)["entries"], [2, 0])

    def test_repeats_removed_only_for_prime_and_never_credited_as_wins_on_draws(self):
        def match(*routes):
            goals = [dict(ours=True, family=r.split("/")[0], route=r) for r in routes]
            goals.append(dict(ours=False, family="wide", route="wide/carry/high"))
            return dict(goals=goals, score=[len(routes), 1], entries=[2, 1], held=[3, 5], high=[2, 2])

        a, b = "wide/carry/high", "wide/carry/low"
        result = summary([match(a, a), match(a, b), match(a, "return/loose/high"), match(a)])
        self.assertEqual((result["wins"], result["draws"], result["wins_ahead"]), (3, 1, 3))
        self.assertEqual((result["unique"], result["once"]), (2, 1))
        self.assertEqual(result["without_route"][a], 0)
        self.assertEqual(result["without_route"][b], 2)
        self.assertEqual(result["score"], [7, 4])


if __name__ == "__main__":
    unittest.main()
