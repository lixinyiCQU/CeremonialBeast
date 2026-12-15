"""Read-only localization/model/portrait checks; Python standard library only."""
import json
import re
from collections import Counter
from pathlib import Path

root = Path(__file__).resolve().parent.parent
errors = []
current_file = None


def unique_keys(items):
    for key, count in Counter(key for key, _ in items).items():
        if count > 1:
            errors.append(f"{current_file}: duplicate key {key}")
    return dict(items)


localization = {}
for current_file in sorted((root / "CeremonialBeast/localization").rglob("*.json")):
    try:
        localization[current_file.relative_to(root).as_posix()] = json.loads(
            current_file.read_text(encoding="utf-8-sig"), object_pairs_hook=unique_keys
        )
    except (ValueError, OSError) as error:
        errors.append(f"{current_file}: {error}")

for folder, base, table in [
    ("Cards", "CeremonialBeastCard", "cards"),
    ("Powers", "(?:CeremonialBeastPower|CustomPowerModel)", "powers"),
    ("Relics", "CeremonialBeastRelic", "relics"),
    ("Potions", "CeremonialBeastPotion", "potions"),
    ("Enchantments", "CustomEnchantmentModel", "enchantments"),
]:
    count = 0
    for source_file in sorted((root / "CeremonialBeastCode" / folder).glob("*.cs")):
        source = source_file.read_text(encoding="utf-8-sig")
        declaration = re.search(
            r"\b(?P<abstract>abstract\s+)?class\s+(?P<name>\w+)[^{;]*?:\s*" + base + r"\b", source
        )
        if declaration is None or declaration["abstract"]:
            continue
        entry = re.sub(r"(?<=[a-z0-9])(?=[A-Z])", "_", declaration["name"]).upper()
        count += 1
        for language in ("eng", "zhs"):
            strings = localization.get(f"CeremonialBeast/localization/{language}/{table}.json", {})
            for suffix in ("title", "description"):
                key = f"CEREMONIALBEAST-{entry}.{suffix}"
                if key not in strings:
                    errors.append(f"{source_file.relative_to(root)}: missing {language}/{table}: {key}")
        if folder == "Cards" and "override string CustomPortraitPath" not in source:
            portrait = root / "CeremonialBeast/images/card_portraits/big" / f"{entry.lower()}.png"
            if not portrait.is_file():
                errors.append(f"{source_file.relative_to(root)}: missing portrait {portrait.name}")
    print(f"{folder}: checked {count} concrete models")

print(f"Parsed {len(localization)} localization JSON files.")
for error in errors:
    print(f"FAIL {error}")
print(f"{'FAIL' if errors else 'PASS'} localization keys and default card portrait paths")
raise SystemExit(1 if errors else 0)
