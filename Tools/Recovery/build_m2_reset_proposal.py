"""Render the agreed-review proposal; never changes game assets or certifies a build."""
from pathlib import Path
from xml.sax.saxutils import escape
import hashlib
import json
import re
import shutil

from PIL import Image as PILImage
from pypdf import PdfReader
from reportlab.lib import colors
from reportlab.lib.styles import ParagraphStyle
from reportlab.platypus import SimpleDocTemplate, Paragraph, Spacer, PageBreak, Image, Table, TableStyle

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / 'Docs/Recovery/Milestone_2_Reset_Proposal.md'
OUT = ROOT / 'output/pdf/Hooligan_Manager_Milestone_2_Recovery_Proposal.pdf'
TEMP = ROOT / 'tmp/pdfs/m2-reset-proposal'
EVIDENCE = ROOT / 'Docs/Recovery/Sources/November_18_References'
ASSETS = {
    'primary_ui': Path(r'C:/Users/User/AppData/Local/Temp/codex-clipboard-f0dddaf3-374f-4383-9361-5e0f56d8a59f.png'),
    'matchday_ui': Path(r'C:/Users/User/AppData/Local/Temp/codex-clipboard-c1c6b46f-3074-470e-998f-5e3e01a5516d.png'),
    'police_hq': Path(r'C:/Users/User/AppData/Local/Temp/codex-clipboard-9f7d13be-53c7-4598-9cd8-8c0420135194.png'),
}
INK = colors.HexColor('#102632')
GREEN = colors.HexColor('#138166')
MUTED = colors.HexColor('#536775')
LIGHT = colors.HexColor('#F0F5F7')
GOLD = colors.HexColor('#B57A16')
WIDTH = 499


def digest(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


def markup(s):
    s = escape(s)
    s = re.sub(r'\*\*(.+?)\*\*', r'<b>\1</b>', s)
    return s


def header(canvas, doc):
    canvas.saveState()
    w, h = doc.pagesize
    canvas.setFillColor(INK)
    canvas.rect(0, h-42, w, 42, stroke=0, fill=1)
    canvas.setFillColor(colors.white)
    canvas.setFont('Helvetica-Bold', 9)
    canvas.drawString(48, h-26, 'HOOLIGAN MANAGER  /  MILESTONE 2')
    canvas.setFont('Helvetica', 8)
    canvas.drawRightString(w-48, h-26, 'DECISION DRAFT | 21 NOV 2026')
    canvas.setStrokeColor(colors.HexColor('#CCD8DF'))
    canvas.line(48, 42, w-48, 42)
    canvas.setFillColor(MUTED)
    canvas.setFont('Helvetica', 8)
    canvas.drawString(48, 28, 'Proposed scope and acceptance plan - not production certification')
    canvas.drawRightString(w-48, 28, str(doc.page))
    canvas.restoreState()


def main():
    OUT.parent.mkdir(parents=True, exist_ok=True)
    TEMP.mkdir(parents=True, exist_ok=True)
    EVIDENCE.mkdir(parents=True, exist_ok=True)
    manifest = []
    figures = {}
    for key, original in ASSETS.items():
        copied = EVIDENCE / (key+'.png')
        if original.exists():
            shutil.copyfile(original, copied)
        if not copied.is_file():
            raise FileNotFoundError(original)
        figures[key] = copied
        manifest.append({'key': key, 'original': str(original), 'copy': str(copied.relative_to(ROOT)), 'sha256': digest(copied), 'authority': 'user-supplied visual reference, not implemented gameplay'})
    (EVIDENCE/'manifest.json').write_text(json.dumps(manifest, indent=2), encoding='utf-8')
    styles = {
        'body': ParagraphStyle('Body', fontName='Helvetica', fontSize=10, leading=13.6, textColor=INK, spaceAfter=9),
        'title': ParagraphStyle('Title', fontName='Helvetica-Bold', fontSize=20, leading=24, textColor=INK, spaceAfter=13),
        'h2': ParagraphStyle('H2', fontName='Helvetica-Bold', fontSize=18, leading=22, textColor=INK, spaceAfter=14),
        'meta': ParagraphStyle('Meta', fontName='Helvetica', fontSize=9, leading=12, textColor=MUTED, spaceAfter=16),
        'cell': ParagraphStyle('Cell', fontName='Helvetica', fontSize=9, leading=12, textColor=INK),
        'headcell': ParagraphStyle('HeadCell', fontName='Helvetica-Bold', fontSize=9, leading=12, textColor=colors.white),
        'bullet': ParagraphStyle('Bullet', fontName='Helvetica', fontSize=10, leading=13.6, textColor=INK, leftIndent=11, firstLineIndent=-9, spaceAfter=8),
        'caption': ParagraphStyle('Caption', fontName='Helvetica', fontSize=9, leading=12, textColor=MUTED, spaceAfter=12),
    }
    text = SOURCE.read_text(encoding='utf-8')
    blocks = text.split('<!-- page -->')
    story = []
    section_pages = []
    for block_index, block in enumerate(blocks):
        if block_index:
            story.append(PageBreak())
        lines = block.strip().splitlines()
        i = 0
        while i < len(lines):
            line = lines[i].strip()
            if not line:
                i += 1
                continue
            if line.startswith('# '):
                story.append(Paragraph(markup(line[2:]), styles['title']))
                i += 1
                if i < len(lines) and lines[i].strip():
                    story.append(Paragraph(markup(lines[i]), styles['meta']))
                    i += 1
                continue
            if line.startswith('## '):
                title = line[3:]
                section_pages.append(title)
                story.append(Paragraph(markup(title), styles['h2']))
                i += 1
                continue
            if line.startswith('[[FIGURE:'):
                key = line.removeprefix('[[FIGURE:').removesuffix(']]')
                p = figures[key]
                with PILImage.open(p) as im:
                    iw, ih = im.size
                max_height = 290 if key != 'police_hq' else 305
                scale = min(WIDTH/iw, max_height/ih)
                image = Image(str(p), width=iw*scale, height=ih*scale)
                image.hAlign = 'CENTER'
                story.extend([image, Spacer(1, 10)])
                i += 1
                continue
            if line.startswith('|'):
                rows = []
                while i < len(lines) and lines[i].strip().startswith('|'):
                    cells = [c.strip() for c in lines[i].strip().strip('|').split('|')]
                    if not all(re.fullmatch(r'[-: ]+', c) for c in cells):
                        rows.append(cells)
                    i += 1
                count = len(rows[0])
                proportions = [0.28, 0.72] if count == 2 else [0.20, 0.44, 0.36] if count == 3 else [0.14, 0.27, 0.31, 0.28]
                formatted = [[Paragraph(markup(c), styles['headcell' if n == 0 else 'cell']) for c in row] for n, row in enumerate(rows)]
                table = Table(formatted, colWidths=[WIDTH*v for v in proportions], repeatRows=1, hAlign='LEFT')
                table.setStyle(TableStyle([
                    ('BACKGROUND', (0,0), (-1,0), INK),
                    ('ROWBACKGROUNDS', (0,1), (-1,-1), [LIGHT, colors.white]),
                    ('VALIGN', (0,0), (-1,-1), 'TOP'),
                    ('LEFTPADDING', (0,0), (-1,-1), 8), ('RIGHTPADDING', (0,0), (-1,-1), 8),
                    ('TOPPADDING', (0,0), (-1,-1), 8), ('BOTTOMPADDING', (0,0), (-1,-1), 8),
                    ('LINEBELOW', (0,0), (-1,0), 2, GREEN),
                    ('LINEBELOW', (0,1), (-1,-1), .3, colors.HexColor('#DBE4E9')),
                ]))
                story.extend([table, Spacer(1,12)])
                continue
            if re.match(r'^(?:- |\d+\. )', line):
                story.append(Paragraph(markup(line), styles['bullet']))
                i += 1
                continue
            para = [line]
            i += 1
            while i < len(lines) and lines[i].strip() and not lines[i].strip().startswith(('#','|','[[FIGURE:','- ')) and not re.match(r'^\d+\. ',lines[i].strip()):
                para.append(lines[i].strip())
                i += 1
            value = ' '.join(para)
            style = styles['meta'] if value.startswith('21 November') else styles['caption'] if block_index >= 11 else styles['body']
            story.append(Paragraph(markup(value), style))
    doc = SimpleDocTemplate(str(OUT), pagesize=(595.276,841.89), rightMargin=48, leftMargin=48, topMargin=62, bottomMargin=58, title='Hooligan Manager - Milestone 2 Recovery Proposal', author='Project planning review', subject='Proposed scope, player loop and acceptance gates')
    doc.build(story, onFirstPage=header, onLaterPages=header)
    reader = PdfReader(OUT)
    pages = [p.extract_text() for p in reader.pages]
    result = {'pdf': str(OUT), 'pages': len(pages), 'sha256': digest(OUT), 'source_sha256': digest(SOURCE), 'reference_images': manifest, 'page_text_lengths': [len(p) for p in pages], 'section_titles': section_pages, 'status': 'PROPOSAL - NO NEW GAME VERIFICATION'}
    (TEMP/'layout-manifest.json').write_text(json.dumps(result, indent=2), encoding='utf-8')
    for n, page in enumerate(pages,1):
        print(f'Page {n}: {len(page)} chars - '+page.splitlines()[3][:90] if len(page.splitlines())>3 else f'Page {n}: {len(page)} chars')
    print(f'Created {OUT} ({len(pages)} pages)')


if __name__ == '__main__':
    main()
