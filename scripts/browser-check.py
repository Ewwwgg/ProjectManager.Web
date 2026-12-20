#!/usr/bin/env python3
"""Playwright E2E. Use a disposable local DB and demo-only accounts."""
from datetime import date, timedelta
from os import environ
from pathlib import Path
from uuid import uuid4
import re

from playwright.sync_api import expect, sync_playwright

base = environ.get("PM_BASE", "http://127.0.0.1:5080").rstrip("/")
screens = Path(environ.get("PM_SCREENSHOTS", str(Path(__file__).resolve().parents[1] / "Screenshots")))
screens.mkdir(parents=True, exist_ok=True)
suffix = uuid4().hex[:7]
password = f"Lab!Browser9{uuid4().hex}"
member_email = f"member-{suffix}@example.test"
owner_email = f"owner-{suffix}@example.test"

def save(page, name):
    # Never capture a populated password input.
    assert all(not x.input_value() for x in page.locator('input[type=password]').all())
    page.screenshot(path=str(screens / (name + ".png")), full_page=True, animations="disabled")

def visit(page, url, code=200):
    response = page.goto(base + url, wait_until="domcontentloaded")
    assert response and response.status == code, f"{url}: expected {code}, got {response.status if response else 'no response'}"
    return response

def submit(page, name):
    page.locator("main").get_by_role("button", name=name, exact=True).click()

def heading(page, text):
    expect(page.locator("main").get_by_role("heading", name=text, exact=True)).to_be_visible()

def register(page, email, label, screenshot=False):
    visit(page, "/Account/Register")
    if screenshot:
        heading(page, "Реєстрація")
        save(page, "HW_Registration")
    page.locator("#DisplayName").fill(label)
    page.locator("#Email").fill(email)
    page.locator("#Password").fill(password)
    page.locator("#ConfirmPassword").fill(password)
    submit(page, "Створити обліковий запис")
    heading(page, "Огляд проєктів")

def login(page, email, secret):
    visit(page, "/Account/Login")
    page.locator("#Email").fill(email)
    page.locator("#Password").fill(secret)
    submit(page, "Увійти")
    heading(page, "Огляд проєктів")

def create_project(page, title, description):
    visit(page, "/Projects/Create")
    page.locator("#Name").fill(title)
    page.locator("#Description").fill(description)
    submit(page, "Створити проєкт")
    heading(page, title)
    return int(re.search(r"/(\d+)(?:\?|$)", page.url).group(1))

def create_task(page, pid, title, member=None):
    visit(page, f"/Tasks/Create?projectId={pid}")
    page.locator("#Title").fill(title)
    page.locator("#Description").fill("Перевірити результат і додати нотатки для команди.")
    page.locator("#DueDate").fill((date.today() + timedelta(days=2)).isoformat())
    if member:
        page.locator("#AssignedUserId").select_option(label=member)
    submit(page, "Створити завдання")
    item = page.get_by_role("article").filter(has=page.get_by_role("heading", name=title, exact=True))
    expect(item).to_be_visible()
    return item

with sync_playwright() as p:
    options = {"headless": True, "args": ["--no-sandbox"]}
    if environ.get("PM_CHROMIUM"):
        options["executable_path"] = environ["PM_CHROMIUM"]
    browser = p.chromium.launch(**options)
    cfg = {"viewport": {"width": 1410, "height": 930}, "ignore_https_errors": True}
    owner = browser.new_context(**cfg)
    member = browser.new_context(**cfg)
    page, peer = owner.new_page(), member.new_page()

    visit(page, "/Account/Login")
    heading(page, "Вхід")
    save(page, "HW_Login")
    register(peer, member_email, "Олена Марченко")
    register(page, owner_email, "Тарас Коваль", True)
    page.locator('.pm-account').get_by_role('button', name='Вийти').click()
    heading(page, "Вхід")
    page.locator("#Email").fill(owner_email)
    page.locator("#Password").fill("Wrong!DemoPassword1")
    submit(page, "Увійти")
    expect(page.get_by_text("Невірна адреса чи пароль", exact=False)).to_be_visible()
    login(page, owner_email, password)
    print("PASS two registrations, logout, invalid password, valid login")

    visit(page, "/Projects/Create")
    assert not page.locator("#Name").evaluate("(input) => input.checkValidity()")
    page.locator("main form").evaluate("(form) => form.noValidate = true")
    submit(page, "Створити проєкт")
    expect(page.get_by_text("Вкажіть назву проєкту.", exact=True)).to_be_visible()
    save(page, "HW_Validation")
    print("PASS native client validation and server rejection of empty project name")

    pid = create_project(page, "Портал команди", "Інструменти для планування та щотижневих оглядів.")
    visit(page, "/")
    expect(page.locator(".pm-progress-row").get_by_text("Портал команди")).to_be_visible()
    save(page, "HW_Shop1")
    title = "Портал команди · випуск 1"
    visit(page, f"/Projects/Edit/{pid}")
    page.locator("#Name").fill(title)
    submit(page, "Зберегти зміни")
    heading(page, title)
    visit(peer, f"/Projects/Details/{pid}", 404)
    page.locator("#member-email").fill(member_email)
    submit(page, "Додати учасника")
    expect(page.locator("#members-heading + ul").get_by_text("Олена Марченко")).to_be_visible()
    visit(peer, f"/Projects/Details/{pid}")
    heading(peer, title)
    expect(peer.locator("main").get_by_role("link", name="Редагувати")).to_have_count(0)
    print("PASS project create/update, independent session and membership isolation")

    task = create_task(page, pid, "Узгодити структуру порталу", "Олена Марченко")
    task.get_by_role("link", name="Редагувати").click()
    page.locator("#Title").fill("Узгодити структуру та навігацію")
    submit(page, "Зберегти зміни")
    expect(page.get_by_role("heading", name="Узгодити структуру та навігацію")).to_be_visible()
    create_task(page, pid, "Підготувати демодані")
    create_task(page, pid, "Перевірити мобільний вигляд")
    visit(page, f"/Projects/Details/{pid}")
    page.locator("#task-query").fill("навігацію")
    page.locator("#task-status").select_option("active")
    page.locator("#task-sort").select_option("title")
    submit(page, "Застосувати")
    expect(page.get_by_role("heading", name="Узгодити структуру та навігацію")).to_be_visible()
    expect(page.get_by_role("heading", name="Перевірити мобільний вигляд")).to_have_count(0)

    visit(peer, "/Notifications")
    expect(peer.get_by_text("Узгодити структуру порталу", exact=False).first).to_be_visible()
    expect(peer.locator("main").get_by_role("button", name="Позначити прочитаним").first).to_be_visible()
    save(peer, "HW_Notifications")
    before = peer.request.get(base + "/Notifications/Count").json()["unread"]
    peer.locator("main").get_by_role("button", name="Позначити прочитаним").first.click()
    expect(peer.locator("main h1")).to_contain_text(f"{before-1} непрочитаних")
    assert peer.request.get(base + "/Notifications/Count").json()["unread"] == before - 1

    visit(peer, f"/Projects/Details/{pid}")
    assigned = peer.get_by_role("article").filter(has=peer.get_by_role("heading", name="Узгодити структуру та навігацію"))
    assigned.get_by_role("button", name="Позначити виконаним").click()
    expect(assigned.get_by_text("Завершено", exact=True)).to_be_visible()
    print("PASS task create/edit/filter & assigned completion; notification unread and mark-read")

    visit(page, "/Projects")
    page.locator("#query").fill("Портал команди")
    submit(page, "Знайти")
    expect(page.get_by_role("heading", name=title)).to_be_visible()
    save(page, "HW_Projects")
    visit(page, f"/Projects/Details/{pid}")
    expect(page.locator("strong").filter(has_text="33%")).to_be_visible()
    save(page, "HW_Tasks")

    # Live UI uses API with cookie + anti-forgery, not a fixture or intercepted request.
    visit(page, "/Home/Workspace")
    item = page.get_by_role("button", name=title, exact=True)
    expect(item).to_be_visible()
    item.click()
    expect(page.get_by_text("Узгодити структуру та навігацію", exact=True)).to_be_visible()
    page.locator("#task-filter").select_option("completed")
    expect(page.get_by_text("Перевірити мобільний вигляд", exact=True)).to_have_count(0)
    page.locator("#task-filter").select_option("all")
    page.locator("#project-search").fill("Портал")
    save(page, "HW_Frontend")
    page.locator("#project-search").clear()
    page.locator("#new-project").click()
    page.locator("#entry-title").fill("Майстерня API")
    page.locator("#entry-description").fill("Створення та оновлення через Fetch API.")
    submit(page, "Зберегти")
    api_project = page.locator("#project-items article", has_text="Майстерня API")
    expect(api_project).to_be_visible()
    api_project.get_by_role("button", name="Майстерня API", exact=True).click()
    page.locator("#new-task").click()
    page.locator("#entry-title").fill("Інтеграційна перевірка")
    submit(page, "Зберегти")
    api_task = page.locator("#task-items article", has_text="Інтеграційна перевірка")
    expect(api_task).to_be_visible()
    api_task.get_by_role("button", name="Редагувати").click()
    page.locator("#entry-title").fill("Інтеграція перевірена")
    submit(page, "Зберегти")
    api_task = page.locator("#task-items article", has_text="Інтеграція перевірена")
    expect(api_task).to_be_visible()
    page.once("dialog", lambda dialog: dialog.accept())
    api_task.get_by_role("button", name="Видалити").click()
    expect(api_task).to_have_count(0)
    api_project.get_by_role("button", name="Редагувати").click()
    page.locator("#entry-title").fill("Майстерня API · перевірено")
    submit(page, "Зберегти")
    api_project = page.locator("#project-items article", has_text="Майстерня API · перевірено")
    expect(api_project).to_be_visible()
    page.once("dialog", lambda dialog: dialog.accept())
    api_project.get_by_role("button", name="Видалити").click()
    expect(api_project).to_have_count(0)
    print("PASS Fetch UI create/edit/delete projects and tasks; search and filter")

    visit(page, "/")
    heading(page, "Огляд проєктів")
    expect(page.locator(".pm-metrics")).to_be_visible()
    expect(page.locator(".pm-progress-row").get_by_text(title)).to_be_visible()
    save(page, "HW_Shop2")
    page.set_viewport_size({"width": 390, "height": 844})
    assert page.evaluate("document.documentElement.scrollWidth <= innerWidth")
    save(page, "HW_Mobile")
    page.set_viewport_size(cfg["viewport"])

    visit(page, "/swagger/index.html")
    expect(page.locator(".swagger-ui .opblock").first).to_be_visible(timeout=10000)
    save(page, "HW_API")

    visit(page, "/Account/Profile")
    expect(page.locator("main")).to_contain_text("Team Member")
    save(page, "HW_Controllers")

    if environ.get("PM_ADMIN_EMAIL") and environ.get("PM_ADMIN_PASSWORD"):
        admin = browser.new_context(**cfg)
        admin_page = admin.new_page()
        login(admin_page, environ["PM_ADMIN_EMAIL"], environ["PM_ADMIN_PASSWORD"])
        visit(admin_page, "/Admin")
        heading(admin_page, "Користувачі та ролі")
        if environ["PM_ADMIN_EMAIL"].endswith(".test") or environ["PM_ADMIN_EMAIL"].endswith(".invalid"):
            save(admin_page, "HW_Identity")
        print("PASS administrator panel")
        admin.close()

    visit(page, f"/Projects/Delete/{pid}")
    submit(page, "Підтвердити видалення")
    visit(page, f"/Projects/Details/{pid}", 404)
    print("PASS dashboard, mobile 390px without horizontal overflow, Swagger, profile, project delete")
    browser.close()
