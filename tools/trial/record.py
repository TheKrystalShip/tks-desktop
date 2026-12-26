#!/usr/bin/env python3
"""Adds a run to RESULTS.md, the newest first: record.py <folder> <version> <system> <harness> <what was tried> [date]. run.sh does it for every run."""
import collections, datetime, json, pathlib, sys

LEDGER = pathlib.Path(__file__).parent / 'RESULTS.md'
HEAD = '|---|---|---|---|---|---|---|\n'


def main(folder, version, system, harness, what, date=None):
    folder = pathlib.Path(folder).resolve()
    by = collections.defaultdict(list)
    for came in json.loads((folder / 'results.json').read_text()):
        by[came['task']].append(came)
    tasks = [f'{name} {sum(c["passed"] for c in these)}/{len(these)}' if these[0]['passed'] is not None else f'{name} read by hand, {len(these)}' for name, these in sorted(by.items())]
    judged = [c for these in by.values() for c in these if c['passed'] is not None]
    total = f'{sum(c["passed"] for c in judged)} of {len(judged)}' if judged else ''
    said = sum(c['saidDone'] for c in judged)
    place = str(folder).replace(str(pathlib.Path.home()), '~')
    row = [date or f'{datetime.date.today()}', f'{version}, {system}', harness, ' '.join(what.split()).replace('|', '/'), f'{total}{f"; {said} said done and not" if said else ""}', ', '.join(tasks), f'`{place}`']
    before, after = LEDGER.read_text().split(HEAD)
    LEDGER.write_text(f'{before}{HEAD}| {" | ".join(row)} |\n{after}')


if __name__ == '__main__':
    main(*sys.argv[1:])
