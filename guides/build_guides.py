"""Render Markdown guides as self-contained HTML and PDF."""
import argparse
import base64
import mimetypes
import os
from pathlib import Path
import re
import sys

import markdown
from playwright.sync_api import sync_playwright

root = Path(__file__).resolve().parent
parser = argparse.ArgumentParser()
parser.add_argument("--language", choices=["en", "it", "all"], default="en")
args = parser.parse_args()
out = root / "dist"
out.mkdir(exist_ok=True)
style = """
body {font: 15px/1.6 system-ui, sans-serif; color: #24243b; max-width: 860px; margin: 40px auto}
h1,h2,h3 {line-height: 1.25; color: #352a86} h2 {border-bottom: 1px solid #ddd; padding-bottom: 8px}
img {max-width: 100%; border: 1px solid #ddd; border-radius: 8px}
pre,code {background: #f1f1f7; border-radius: 4px} pre {padding: 12px; white-space: pre-wrap}
@page {size: A4; margin: 18mm} @media print {body {margin: 0; max-width: none} h2,h3,img {break-after: avoid} img {max-height: 190mm}}
"""


def inline_image(match, source):
    path = (source.parent / match.group(1)).resolve()
    if not path.is_relative_to(root) or not path.is_file():
        raise ValueError(f"Missing or invalid guide image: {match.group(1)}")
    mime = mimetypes.guess_type(path)[0] or "application/octet-stream"
    data = base64.b64encode(path.read_bytes()).decode()
    return f"data:{mime};base64,{data}"


sources = sorted((root / "raw").glob("*.md"))
sources = [p for p in sources if args.language == "all" or p.name.endswith(f".{args.language}.md")]
if not sources:
    sys.exit("No matching guide sources.")
with sync_playwright() as playwright:
    browser = playwright.chromium.launch(executable_path=os.environ.get("FACTORY_CHROMIUM_PATH"))
    for source in sources:
        html = markdown.markdown(source.read_text(), extensions=["fenced_code", "tables"])
        html = re.sub(r'(?<=src=")([^":]+)(?=")', lambda m: inline_image(m, source), html)
        document = f'<!doctype html><html><head><meta charset="utf-8"><style>{style}</style></head><body>{html}</body></html>'
        stem = source.name.removesuffix(".md")
        (out / f"{stem}.html").write_text(document)
        page = browser.new_page()
        page.set_content(document, wait_until="load")
        page.pdf(path=str(out / f"{stem}.pdf"), print_background=True, prefer_css_page_size=True)
        page.close()
    browser.close()
