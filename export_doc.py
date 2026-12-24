import os
import sys
import re
import argparse

def xml_esc(t):
    t = t.replace('&', '&amp;').replace('<', '&lt;').replace('>', '&gt;')
    t = re.sub(r'\*\*(.+?)\*\*', r'<b>\1</b>', t)
    t = re.sub(r'__(.+?)__', r'<b>\1</b>', t)
    t = re.sub(r'\*(.+?)\*', r'<i>\1</i>', t)
    t = re.sub(r'_(.+?)_', r'<i>\1</i>', t)
    t = re.sub(r'`(.+?)`', r'<font name="Courier">\1</font>', t)
    return t

def markdown_to_docx(md_text, output_path, title='Document'):
    from docx import Document
    from docx.shared import Inches, Pt, RGBColor
    from docx.enum.text import WD_ALIGN_PARAGRAPH

    doc = Document()
    for section in doc.sections:
        section.top_margin = Inches(1)
        section.bottom_margin = Inches(1)
        section.left_margin = Inches(1)
        section.right_margin = Inches(1)

    lines = md_text.splitlines()
    in_code_block = False
    code_lines = []

    for line in lines:
        stripped = line.strip()
        if stripped.startswith('```'):
            if in_code_block:
                code_text = '\n'.join(code_lines)
                p = doc.add_paragraph()
                p.paragraph_format.left_indent = Inches(0.3)
                p.paragraph_format.space_after = Pt(6)
                p.paragraph_format.space_before = Pt(6)
                run = p.add_run(code_text)
                run.font.name = 'Consolas'
                run.font.size = Pt(9.5)
                run.font.color.rgb = RGBColor(40, 44, 52)
                code_lines = []
                in_code_block = False
            else:
                in_code_block = True
                code_lines = []
            continue

        if in_code_block:
            code_lines.append(line)
            continue

        if not stripped:
            continue

        if stripped.startswith('# '):
            doc.add_heading(stripped[2:], level=1)
        elif stripped.startswith('## '):
            doc.add_heading(stripped[3:], level=2)
        elif stripped.startswith('### '):
            doc.add_heading(stripped[4:], level=3)
        elif stripped.startswith('#### '):
            doc.add_heading(stripped[5:], level=4)
        elif stripped.startswith('- ') or stripped.startswith('* '):
            doc.add_paragraph(stripped[2:], style='List Bullet')
        elif re.match(r'^\d+\.\s+', stripped):
            item = re.sub(r'^\d+\.\s+', '', stripped)
            doc.add_paragraph(item, style='List Number')
        elif stripped.startswith('> '):
            p = doc.add_paragraph()
            p.paragraph_format.left_indent = Inches(0.4)
            run = p.add_run(stripped[2:])
            run.italic = True
        else:
            p = doc.add_paragraph()
            # Parse inline bold / italic
            parts = re.split(r'(\*\*.*?\*\*|\*.*?\*|`.*?`)', line)
            for part in parts:
                if not part:
                    continue
                if part.startswith('**') and part.endswith('**') and len(part) >= 4:
                    r = p.add_run(part[2:-2])
                    r.bold = True
                elif part.startswith('*') and part.endswith('*') and len(part) >= 2:
                    r = p.add_run(part[1:-1])
                    r.italic = True
                elif part.startswith('`') and part.endswith('`') and len(part) >= 2:
                    r = p.add_run(part[1:-1])
                    r.font.name = 'Consolas'
                    r.font.size = Pt(9.5)
                else:
                    p.add_run(part)

    doc.save(output_path)

def markdown_to_pdf(md_text, output_path, title='Document'):
    from reportlab.lib.pagesizes import letter
    from reportlab.platypus import SimpleDocTemplate, Paragraph, Spacer, Preformatted
    from reportlab.lib.styles import getSampleStyleSheet, ParagraphStyle
    from reportlab.lib import colors

    doc = SimpleDocTemplate(output_path, pagesize=letter, rightMargin=54, leftMargin=54, topMargin=54, bottomMargin=54)
    styles = getSampleStyleSheet()
    story = []

    code_style = ParagraphStyle(
        'CodeStyle',
        parent=styles['Normal'],
        fontName='Courier',
        fontSize=9,
        leading=12,
        textColor=colors.HexColor('#222222'),
        backColor=colors.HexColor('#f4f4f5'),
        spaceBefore=6,
        spaceAfter=6,
        leftIndent=12,
        rightIndent=12
    )

    h1_style = ParagraphStyle('H1', parent=styles['Heading1'], fontSize=18, leading=22, spaceAfter=8, spaceBefore=12, textColor=colors.HexColor('#111827'))
    h2_style = ParagraphStyle('H2', parent=styles['Heading2'], fontSize=14, leading=18, spaceAfter=6, spaceBefore=10, textColor=colors.HexColor('#1f2937'))
    h3_style = ParagraphStyle('H3', parent=styles['Heading3'], fontSize=12, leading=15, spaceAfter=4, spaceBefore=8, textColor=colors.HexColor('#374151'))
    body_style = ParagraphStyle('Body', parent=styles['Normal'], fontSize=10.5, leading=15, spaceAfter=6, textColor=colors.HexColor('#1f2937'))
    quote_style = ParagraphStyle('Quote', parent=styles['Normal'], fontSize=10, leading=14, leftIndent=20, textColor=colors.HexColor('#4b5563'))

    lines = md_text.splitlines()
    in_code_block = False
    code_lines = []

    for line in lines:
        stripped = line.strip()
        if stripped.startswith('```'):
            if in_code_block:
                code_text = '\n'.join(code_lines)
                story.append(Preformatted(code_text, code_style))
                story.append(Spacer(1, 4))
                code_lines = []
                in_code_block = False
            else:
                in_code_block = True
                code_lines = []
            continue

        if in_code_block:
            code_lines.append(line)
            continue

        if not stripped:
            story.append(Spacer(1, 4))
            continue

        if stripped.startswith('# '):
            story.append(Paragraph(xml_esc(stripped[2:]), h1_style))
        elif stripped.startswith('## '):
            story.append(Paragraph(xml_esc(stripped[3:]), h2_style))
        elif stripped.startswith('### '):
            story.append(Paragraph(xml_esc(stripped[4:]), h3_style))
        elif stripped.startswith('- ') or stripped.startswith('* '):
            story.append(Paragraph('&bull;&nbsp;&nbsp;' + xml_esc(stripped[2:]), body_style))
        elif re.match(r'^\d+\.\s+', stripped):
            num = re.match(r'^(\d+\.)\s+', stripped).group(1)
            item = re.sub(r'^\d+\.\s+', '', stripped)
            story.append(Paragraph(f'{num}&nbsp;&nbsp;' + xml_esc(item), body_style))
        elif stripped.startswith('> '):
            story.append(Paragraph(xml_esc(stripped[2:]), quote_style))
        else:
            story.append(Paragraph(xml_esc(line), body_style))

    doc.build(story)

def main():
    parser = argparse.ArgumentParser(description='WraithDown Markdown Exporter')
    parser.add_argument('--format', required=True, choices=['docx', 'pdf'])
    parser.add_argument('--input', required=True)
    parser.add_argument('--output', required=True)
    parser.add_argument('--title', default='Document')
    args = parser.parse_args()

    with open(args.input, 'r', encoding='utf-8') as f:
        md_text = f.read()

    if args.format == 'docx':
        markdown_to_docx(md_text, args.output, title=args.title)
    elif args.format == 'pdf':
        markdown_to_pdf(md_text, args.output, title=args.title)

if __name__ == '__main__':
    main()
