import argparse
import gzip
import re
import sys
from zipfile import ZipFile

# Gzip bytes. Set in #48 from the sizes of 2 December 2026 (41565, 24687 and 143102), with about a tenth of room.
# A change that needs more raises its number here, in the pull request that needs it.
BUDGETS = {
    "stylesheet": 49_000,
    "initializer": 28_066,
    "assembly": 161_700,
}


def required_entry(names, path, pattern=None):
    matcher = re.compile(pattern or re.escape(path))
    matches = [name for name in names if matcher.fullmatch(name)]
    if not matches:
        raise SystemExit(f"Missing required package entry: {path}")
    if len(matches) > 1:
        raise SystemExit(f"Ambiguous package entry for {path}: {', '.join(matches)}")
    return matches[0]


def size_report(package):
    rows = [
        "## Release package size", "",
        "Each asset is gzipped separately at level 9, and fails the check past its budget.", "",
        "| Package entry | Gzip bytes | Budget |", "| --- | ---: | ---: |",
    ]
    over = []
    with ZipFile(package) as archive:
        names = archive.namelist()
        assets = {
            "stylesheet": required_entry(names, "staticwebassets/fluentcms-components.css"),
            "initializer": required_entry(names, "staticwebassets/FluentCMS.Components.lib.module.js",
                                          r"staticwebassets/FluentCMS\.Components(?:\.[a-z0-9]{10})?\.lib\.module\.js"),
            "assembly": required_entry(names, "lib/net10.0/FluentCMS.Components.dll"),
        }
        for asset, name in assets.items():
            size = len(gzip.compress(archive.read(name), compresslevel=9, mtime=0))
            budget = BUDGETS[asset]
            rows.append(f"| `{name}` | {size} | {budget} |")
            if size > budget:
                over.append(f"{name} is {size} gzip bytes, {size - budget} past its budget of {budget}.")
    return "\n".join(rows), over


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Report the gzipped sizes of the shipping library assets and check their budgets.")
    parser.add_argument("package", help="path to the Release .nupkg")
    report, over = size_report(parser.parse_args().package)
    print(report)
    if over:
        sys.exit("\n".join(over))
