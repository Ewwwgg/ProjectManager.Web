#!/usr/bin/env python3
"""Build the Ukrainian project defense deck from genuine screenshots."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

from PIL import Image
from pptx import Presentation
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE
from pptx.enum.text import MSO_ANCHOR
from pptx.util import Inches, Pt

BASE = Path(__file__).resolve().parents[1]
W, H = 13.333, 7.5
NAVY, PANEL, BORDER = '101828', '1B293F', '34425A'
WHITE, MUTED, GREEN, BLUE = 'F4F7FB', 'B0C1D9', '69EBB4', '83AFFF'
FONT = 'DejaVu Sans'


def color(hex_value):
    return RGBColor.from_string(hex_value)


def xy(*values):
    return (Inches(value) for value in values)


def rect(slide, l, t, w, h, fill, outline=None, radius=False):
    s = slide.shapes.add_shape(
        MSO_SHAPE.ROUNDED_RECTANGLE if radius else MSO_SHAPE.RECTANGLE,
        *xy(l, t, w, h)
    )
    s.fill.solid()
    s.fill.fore_color.rgb = color(fill)
    if outline:
        s.line.color.rgb = color(outline)
        s.line.width = Pt(0.8)
    else:
        s.line.fill.background()
    if radius:
        s.adjustments[0] = 0.095
    return s


def label(slide, l, t, w, h, value, size, ink=WHITE, bold=False):
    f = slide.shapes.add_textbox(*xy(l, t, w, h)).text_frame
    f.word_wrap = True
    f.margin_left = f.margin_right = f.margin_top = f.margin_bottom = 0
    f.vertical_anchor = MSO_ANCHOR.TOP
    lines = value.split('\n')
    for i, line in enumerate(lines):
        p = f.paragraphs[0] if i == 0 else f.add_paragraph()
        p.space_after = Pt(3)
        p.line_spacing = 1.10
        r = p.add_run()
        r.text = line
        r.font.name = FONT
        r.font.size = Pt(size)
        r.font.bold = bold
        r.font.color.rgb = color(ink)
    return f


def decorate(slide, index, section):
    slide.background.fill.solid()
    slide.background.fill.fore_color.rgb = color(NAVY)
    rect(slide, 0, 0, W, 0.08, GREEN)
    label(slide, .57, .37, 5.3, .28, 'PROJECTMANAGER.WEB  /  IT STEP', 11, GREEN, True)
    label(slide, 8.8, .37, 4, .28, section.upper(), 11, MUTED, True)
    rect(slide, .57, 7.03, 12.19, .015, BORDER)
    label(slide, .57, 7.14, 9.5, .25, 'ЄГОР СКІДЕНЕЦЬ   •   PV411', 10, MUTED, True)
    label(slide, 11.67, 7.13, 1, .25, f'{index:02}  /  15', 10, GREEN, True)


def card(slide, l, t, w, h, idx, heading, detail):
    rect(slide, l, t, w, h, PANEL, BORDER, True)
    label(slide, l + .23, t + .20, w - .46, .25, idx, 11, GREEN, True)
    label(slide, l + .23, t + .62, w - .46, .73, heading, 22, WHITE, True)
    label(slide, l + .23, t + 1.48, w - .46, h - 1.5, detail, 13, MUTED)


def diagram(slide, cells):
    for i, (heading, detail) in enumerate(cells):
        col, row = i % 3, i // 3
        card(slide, .57 + col * 4.13, 2.32 + row * 2.25, 3.93, 2.08, f'{i+1:02}', heading, detail)


def screenshot(slide, path, x, y, w, h):
    rect(slide, x, y, w, h, PANEL, BORDER, True)
    if not path:
        label(slide, x + .35, y + .38, w - .7, .65, 'Знімок екрана не додано', 18, MUTED)
        return
    with Image.open(path) as img:
        iw, ih = img.size
    scale = min((w-.16)/iw, (h-.16)/ih)
    slide.shapes.add_picture(str(path), *xy(
        x + (w-iw*scale)/2, y + (h-ih*scale)/2, iw*scale, ih*scale
    ))


def screenshot_slide(slide, facts, evidence):
    for i, (title, message) in enumerate(facts):
        yy = 2.41 + i * 1.28
        rect(slide, .58, yy + .06, .045, .83, GREEN)
        label(slide, .78, yy, 3.29, .31, title, 17, WHITE, True)
        label(slide, .78, yy + .39, 3.23, .79, message, 13, MUTED)
    # Two landscape images stack for comfortable reading; one fills the panel.
    if len(evidence) == 2:
        screenshot(slide, evidence[0], 4.3, 2.20, 8.46, 2.23)
        screenshot(slide, evidence[1], 4.3, 4.53, 8.46, 2.23)
    else:
        screenshot(slide, evidence[0], 4.3, 2.20, 8.46, 4.56)


# Evidence is never fabricated. Only real captures in Screenshots are embedded.
DECK = [
    ('01  /  ПРО ПРОЄКТ', 'Керування проєктами та задачами',
     'Робочий простір, у якому видно стан проєкту, відповідальних і наступні кроки.',
     [
         ('Власник', 'Створює проєкт, формує команду та призначає задачі.'),
         ('Команда', 'Бачить доступні проєкти й працює з призначеними задачами.'),
         ('Партнер', 'Отримує контрольований доступ до даних через API.'),
     ], ['HW_Frontend.png']),
    ('01  /  ПРО ПРОЄКТ', 'Технології й відповідальність',
     'Один застосунок, одна база даних, два способи входу для різних клієнтів.',
     [
         ('ASP.NET Core', 'MVC, Razor Views, C#'),
         ('EF Core', 'DbContext і міграції'),
         ('SQL Server', 'Дані та зв’язки'),
         ('Identity', 'Облікові записи й ролі'),
         ('REST і Swagger', 'Інтерфейс для API-клієнтів'),
         ('Bootstrap 5', 'Адаптивні форми й Fetch'),
     ], []),
    ('02  /  АРХІТЕКТУРА', 'Як проходить запит',
     'Від дії користувача до збереження даних або відповіді API.',
     [
         ('01  Запит', 'Razor або зовнішній клієнт'),
         ('02  Доступ', 'Cookie або Bearer + політики'),
         ('03  Модель', 'DTO, форми, валідація'),
         ('04  Контролер', 'Вибір дії та HTTP-результату'),
         ('05  Дані', 'EF Core запитує SQL Server'),
         ('06  Відповідь', 'HTML або JSON без секретів'),
     ], []),
    ('02  /  АРХІТЕКТУРА', 'Схема бази даних',
     'Проєкт належить користувачу; задачі й учасники прив’язані до проєкту.',
     [
         ('ApplicationUser', 'Обліковий запис Identity'),
         ('Project', 'OwnerId → ApplicationUser'),
         ('ProjectTask', 'ProjectId + виконавець'),
         ('ProjectMember', 'Проєкт + користувач'),
         ('Notification', 'Одержувач + подія'),
         ('Identity roles', 'Користувач ↔ роль'),
     ], []),
    ('03  /  ДЕМОНСТРАЦІЯ', 'Огляд стану роботи',
     'Dashboard підсумовує показники для доступних користувачу проєктів.',
     [
         ('Масштаб', 'Кількість проєктів і задач.'),
         ('Статуси', 'Активні, виконані й прострочені задачі.'),
         ('Планування', 'Найближчі строки та відсоток виконання.'),
     ], ['HW_Shop2.png']),
    ('03  /  ДЕМОНСТРАЦІЯ', 'Керування проєктами',
     'Власник може створювати, редагувати й видаляти власні проєкти.',
     [
         ('Каталог', 'Перелік проєктів, доступних поточному користувачу.'),
         ('Деталі', 'Опис, прогрес, команда та задачі в контексті проєкту.'),
         ('Членство', 'Доступ команди не дорівнює праву змінювати проєкт.'),
     ], ['HW_Projects.png']),
    ('03  /  ДЕМОНСТРАЦІЯ', 'Від задачі до результату',
     'Строк, виконавець і стан задачі зберігаються разом із проєктом.',
     [
         ('Призначення', 'Виконавця вибирає власник з учасників проєкту.'),
         ('Дії', 'Власник керує задачею, виконавець змінює її стан.'),
         ('Навігація', 'Пошук і фільтри допомагають знайти потрібну роботу.'),
     ], ['HW_Tasks.png']),
    ('04  /  БЕЗПЕКА', 'Реєстрація та вхід',
     'Власні екрани MVC використовують сервіси ASP.NET Core Identity.',
     [
         ('Реєстрація', 'Унікальна електронна пошта та правила для паролів.'),
         ('Вхід', 'Перевірка пароля Identity та браузерна сесія.'),
         ('Вихід', 'POST із захистом; повернення лише на локальні адреси.'),
     ], ['HW_Registration.png', 'HW_Login.png']),
    ('04  /  БЕЗПЕКА', 'Ролі та JWT',
     'JWT для API-клієнтів не замінює перевірку прав на конкретний проєкт.',
     [
         ('Ролі', 'Admin, Project Manager, Team Member і окрема політика для партнерів.'),
         ('Токен', 'Сервер перевіряє підпис, строк дії, видавця та аудиторію.'),
         ('Адміністратор', 'Створення ролі й призначення її іншому користувачу.'),
     ], ['HW_Roles.png', 'HW_JWT.png']),
    ('04  /  БЕЗПЕКА', 'REST API та Swagger',
     'Swagger описує запити, відповіді та схему авторизації.',
     [
         ('Ресурси', 'Проєкти, задачі й дані поточного користувача.'),
         ('DTO', 'Не повертають хеші паролів і внутрішні поля Identity.'),
         ('Контроль', 'API повертає код помилки, коли доступ або дані невалідні.'),
     ], ['HW_API.png']),
    ('04  /  БЕЗПЕКА', 'Валідація й захист даних',
     'Сервер не покладається на браузерні перевірки.',
     [
         ('Вхідні дані', 'DataAnnotations і перевірки існування та членства.'),
         ('Форми', 'Прив’язані моделі вводу, кодування Razor і CSRF-токен.'),
         ('Ресурс', 'Перевірка доступу до проєкту чи задачі за ID.'),
     ], ['HW_Validation.png']),
    ('05  /  ПОВСЯКДЕННА РОБОТА', 'Сповіщення та налаштування',
     'Сповіщення допомагають не пропустити зміни в доступних проєктах.',
     [
         ('Події', 'Призначення задачі, зміна проєкту та наближення строку.'),
         ('Вхідні', 'Непрочитані сповіщення позначаються в інтерфейсі.'),
         ('Профіль', 'Користувач керує власними налаштуваннями.'),
     ], ['HW_Notifications.png']),
    ('05  /  ПОВСЯКДЕННА РОБОТА', 'Тестування та результати',
     'Докази запуску додаються з тестової сесії; точні результати наведені в README.',
     [
         ('HTTP', 'Перевірки входу, ролей, відмов і валідних запитів.'),
         ('SQL Server', 'Міграції, запис і повторне читання даних після запуску.'),
         ('Браузер', 'Скріншоти інтерфейсу, зокрема на вузькому екрані.'),
     ], ['HW_SQL.png', 'HW_Mobile.png']),
    ('06  /  ПІДСУМОК', 'Що можна показати на захисті',
     'Один сценарій поєднує командну роботу, перевірку доступу та збереження даних.',
     [
         ('Проєкт', 'Створити проєкт та додати учасника.'),
         ('Задача', 'Призначити виконавця й завершити задачу.'),
         ('Перевірка', 'Порівняти доступ двох користувачів.'),
         ('API', 'Виконати авторизований запит.'),
         ('Відтворення', 'Запустити застосунок за README.'),
         ('Код', 'github.com/Ewwwgg/\nProjectManager.Web'),
     ], []),
]


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--screenshots', type=Path, default=BASE/'Screenshots')
    p.add_argument('--output', type=Path, default=BASE)
    p.add_argument('--allow-missing', action='store_true',
                   help='Render a draft with explicit missing screenshot notices.')
    p.add_argument('--skip-pdf', action='store_true',
                   help='Build the editable PPTX only.')
    args = p.parse_args()
    missing = sorted({name for slide in DECK for name in slide[4]
                      if not (args.screenshots/name).is_file()})
    if missing and not args.allow_missing:
        p.error('Missing genuine screenshots: ' + ', '.join(missing))
    office = shutil.which('soffice') or shutil.which('libreoffice')
    if not args.skip_pdf and not office:
        p.error('LibreOffice is needed for PDF output (or pass --skip-pdf).')
    args.output.mkdir(parents=True, exist_ok=True)
    prs = Presentation()
    prs.slide_width, prs.slide_height = xy(W, H)
    prs.core_properties.title = 'ProjectManager.Web — захист проєкту'
    prs.core_properties.author = 'Єгор Скіденець, PV411'
    prs.core_properties.subject = 'Навчальний проєкт IT STEP · ASP.NET Core'
    blank = prs.slide_layouts[6]

    slide = prs.slides.add_slide(blank)
    decorate(slide, 1, 'Захист навчального проєкту')
    rect(slide, 8.15, 1.47, 4.56, 4.92, PANEL, BORDER, True)
    label(slide, .58, 1.65, 7, .45, 'НАВЧАЛЬНИЙ ПРОЄКТ ASP.NET CORE', 14, GREEN, True)
    label(slide, .55, 2.33, 7.53, 1.16, 'ProjectManager', 55, WHITE, True)
    label(slide, .60, 3.37, 7.41, .8, 'Керування проєктами й задачами', 26, BLUE, True)
    label(slide, .61, 4.57, 6.9, .78, 'Єгор Скіденець  •  PV411', 23, WHITE, True)
    label(slide, .61, 5.47, 6.9, .42, 'Комп’ютерна Академія IT STEP', 15, MUTED)
    for i, (number, heading) in enumerate([
        ('01', 'Проєкти й команда'),
        ('02', 'Ролі та REST API'),
        ('03', 'Перевірки й результати'),
    ]):
        yy = 2.25 + i * 1.05
        label(slide, 8.56, yy, .65, .6, number, 17, GREEN, True)
        label(slide, 9.27, yy, 3.09, .62, heading, 17, WHITE, True)
        rect(slide, 8.56, yy + .65, 3.75, .012, BORDER)

    for index, (section, title, subtitle, blocks, screenshots) in enumerate(DECK, start=2):
        slide = prs.slides.add_slide(blank)
        decorate(slide, index, section)
        label(slide, .56, .94, 12.15, .69, title, 35, WHITE, True)
        label(slide, .58, 1.69, 12.05, .51, subtitle, 17, MUTED)
        if screenshots:
            screenshot_slide(slide, blocks,
                [args.screenshots/n if (args.screenshots/n).is_file() else None
                 for n in screenshots])
        else:
            diagram(slide, blocks)

    out = args.output/'ProjectManager_Presentation.pptx'
    prs.save(out)
    print(out)
    if not args.skip_pdf:
        with tempfile.TemporaryDirectory(prefix='pm-office-') as cache:
            subprocess.run([
                office, f'-env:UserInstallation={Path(cache).as_uri()}', '--headless',
                '--convert-to', 'pdf', '--outdir', str(args.output.resolve()), str(out.resolve())
            ], check=True, timeout=90,
                env={**os.environ, 'HOME': cache, 'XDG_CACHE_HOME': cache})
        pdf = out.with_suffix('.pdf')
        if not pdf.is_file() or not pdf.stat().st_size:
            raise RuntimeError('LibreOffice did not produce PDF output.')
        print(pdf)


if __name__ == '__main__':
    main()
