#!/usr/bin/env python3
"""Dependency-free checks for BRQ Mouse Studio's static bilingual site."""
from html.parser import HTMLParser
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
html = (ROOT / "index.html").read_text(encoding="utf-8")
js = (ROOT / "app.js").read_text(encoding="utf-8")

class SiteParser(HTMLParser):
    def __init__(self):
        super().__init__()
        self.ids = set()
        self.hrefs = []
        self.i18n = set()
        self.id_duplicates = set()
    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if "id" in attrs:
            if attrs["id"] in self.ids:
                self.id_duplicates.add(attrs["id"])
            self.ids.add(attrs["id"])
        if tag == "a" and "href" in attrs:
            self.hrefs.append(attrs["href"])
        if "data-i18n" in attrs:
            self.i18n.add(attrs["data-i18n"])

parser = SiteParser()
parser.feed(html)
assert not parser.id_duplicates, f"Duplicate HTML id(s): {sorted(parser.id_duplicates)}"
missing = sorted(href[1:] for href in parser.hrefs if href.startswith("#") and len(href) > 1 and href[1:] not in parser.ids)
assert not missing, f"Broken in-page link(s): {missing}"
missing_keys = sorted(key for key in parser.i18n if not re.search(rf"\b{re.escape(key)}\s*:", js))
assert not missing_keys, f"Missing translation key(s): {missing_keys}"
assert 'statePlanned' in parser.i18n and 'stateAvailable' in parser.i18n, "Feature availability labels must remain explicit."
assert "Screen Monitor / OCR" in html and "Smart Macros" in html, "Planned tools must be disclosed, not implied to work."
assert "not a screenshot" in html.lower() or "ليس لقطة شاشة" in html, "The hero concept must not be presented as a real screenshot."
print(f"Site checks passed: {len(parser.ids)} unique ids, {len(parser.hrefs)} links, {len(parser.i18n)} translated keys.")
