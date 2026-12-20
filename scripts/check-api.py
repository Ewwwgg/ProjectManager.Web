#!/usr/bin/env python3
"""Integration checks against a real, isolated local ProjectManager database."""
import argparse
from datetime import datetime, timezone
from html.parser import HTMLParser
from http.cookiejar import CookieJar
import json
import os
import re
import socket
import time
from urllib.error import HTTPError
from urllib.parse import urlencode, urlparse
from urllib.request import build_opener, HTTPCookieProcessor, HTTPRedirectHandler, ProxyHandler, Request
from uuid import uuid4


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


class AntiForgery(HTMLParser):
    def __init__(self, markup):
        super().__init__()
        self.value = None
        self.feed(markup)

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == 'input' and attrs.get('name') == '__RequestVerificationToken':
            self.value = attrs.get('value')


def opener():
    return build_opener(ProxyHandler({}), NoRedirect(), HTTPCookieProcessor(CookieJar()))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--url', default='http://127.0.0.1:5189')
    parser.add_argument('--expiry', action='store_true',
                        help='Wait for a real short-lived server-issued token; requires Jwt__LifetimeMinutes=1.')
    args = parser.parse_args()
    if urlparse(args.url).hostname not in ('localhost', '127.0.0.1', '::1'):
        parser.error('Run only against an isolated local test instance.')
    api = opener()
    browser = opener()
    count = 0

    def req(label, expected, path, method='GET', body=None, token=None, client=api, form=False):
        nonlocal count
        headers = {'Accept': 'application/json' if not form else 'text/html'}
        data = None
        if token is not None:
            headers['Authorization'] = 'Bearer ' + token
        if body is not None:
            headers['Content-Type'] = 'application/x-www-form-urlencoded' if form else 'application/json'
            data = (urlencode(body) if form else json.dumps(body)).encode()
        r = Request(args.url.rstrip('/') + path, data, headers, method=method)
        try:
            response = client.open(r, timeout=20)
        except HTTPError as e:
            response = e
        with response:
            status, raw = response.code, response.read()
            if status != expected:
                raise AssertionError(f'{label}: HTTP {status}; очікували {expected}')
            mime = response.headers.get('Content-Type', '')
            value = json.loads(raw) if 'json' in mime and raw else raw.decode(errors='replace')
            print(f'{status:3}  {label}', flush=True)
            count += 1
            return value, response.headers

    def register(tag):
        body = dict(email=f'{tag}-{suffix}@example.test', displayName='Учасник ' + tag,
                    password=password, roles=['Admin'])
        user, _ = req(f'Реєстрація: {tag}', 201, '/api/users/register', 'POST', body)
        assert user['roles'] == ['Team Member'], 'Роль з тіла запиту не була проігнорована.'
        return body, user

    def login(body, label):
        result, _ = req(label, 200, '/api/users/login', 'POST',
                        {'email': body['email'], 'password': body['password']})
        assert result['tokenType'] == 'Bearer'
        assert re.fullmatch(r'[A-Za-z0-9_.-]+', result['accessToken'])
        return result

    def browser_login(body):
        html, _ = req('Форма входу з анти-CSRF', 200, '/Account/Login', client=browser, form=True)
        csrf = AntiForgery(html).value
        assert csrf, 'CSRF токен відсутній'
        _, headers = req('Вхід через локальну cookie-сесію', 302, '/Account/Login', 'POST',
                         dict(Email=body['email'], Password=body['password'],
                              ReturnUrl='https://example.test/unsafe', __RequestVerificationToken=csrf),
                         client=browser, form=True)
        location = headers.get('Location', '')
        assert location.startswith('/') and not location.startswith('//'), 'Очікували локальний redirect.'
        cookies = headers.get_all('Set-Cookie', [])
        assert any(cookie.startswith('pm.session=') and 'httponly' in cookie.casefold()
                   for cookie in cookies), 'Cookie сесії без HttpOnly або відсутня.'

    suffix = uuid4().hex[:8]
    password = 'Ab7!' + uuid4().hex
    print('ProjectManager API · інтеграційні перевірки', flush=True)
    print('Токени, ключі й паролі не виводяться. Тестова база має бути окремою.', flush=True)
    req('SQL Server readiness probe', 200, '/health/ready')
    req('Список проєктів без Bearer/JWT', 401, '/api/projects')
    req('Неправильна адреса й короткий пароль', 400, '/api/users/register', 'POST',
        dict(email='invalid', password='1', displayName=''))
    owner_body, owner = register('owner')
    member_body, member = register('member')
    req('Повторна адреса електронної пошти', 400, '/api/users/register', 'POST', owner_body)
    req('Неправильний пароль', 401, '/api/users/login', 'POST', dict(email=owner_body['email'], password='Wrong4password!'))
    ordinary = login(owner_body, 'Вхід: сервер видав JWT (не показано)')
    req('Запит чинним JWT без Partner', 403, '/api/projects', token=ordinary['accessToken'])
    req('Непривілейований користувач не може призначити собі Admin', 403, '/api/users/roles/assign',
        'POST', dict(userId=owner['id'], role='Admin'), token=ordinary['accessToken'])
    req('Непривілейований користувач не створює роль', 403, '/api/users/roles',
        'POST', dict(role='TestRole'), token=ordinary['accessToken'])
    admin = login({'email': os.environ['Seed__AdminEmail'], 'password': os.environ['Seed__AdminPassword']},
                  'Вхід адміністратора')
    admin_jwt = admin['accessToken']
    role = 'Audit-' + suffix
    req('CreateRole: адміністратор створює роль', 201, '/api/users/roles', 'POST', dict(role=role), token=admin_jwt)
    req('CreateRole: повторна назва ролі', 409, '/api/users/roles', 'POST', dict(role=role), token=admin_jwt)
    req('AssignRole: адміністратор призначає навчальну роль', 204, '/api/users/roles/assign', 'POST',
        dict(userId=owner['id'], role=role), token=admin_jwt)
    for user in (owner, member):
        req('AssignRole: дозвіл Partner для ізольованого облікового запису', 204, '/api/users/roles/assign', 'POST',
            dict(userId=user['id'], role='Partner'), token=admin_jwt)
    owner_signed = login(owner_body, 'Повторний вхід власника з оновленими ролями')
    jwt = owner_signed['accessToken']
    member_jwt = login(member_body, 'Вхід другого користувача')['accessToken']
    me, _ = req('GET /api/users/me: поточний користувач', 200, '/api/users/me', token=jwt)
    assert {'Partner', role, 'Team Member'} <= set(me['roles']) and 'Admin' not in me['roles']
    assert set(me) == {'id', 'email', 'displayName', 'roles'}
    req('Дозволений Partner: список доступних проєктів', 200, '/api/projects', token=jwt)
    req('Некоректний JWT відхилено', 401, '/api/projects', token='invalid')
    req('Назва проєкту довша за 100 символів', 400, '/api/projects', 'POST', dict(name='A'*101), token=jwt)
    req('Порожня назва проєкту', 400, '/api/projects', 'POST', dict(name='   '), token=jwt)
    project, _ = req('Створення проєкту власником', 201, '/api/projects', 'POST',
                     dict(name='Інтеграція ' + suffix, description='Дані навчального тесту', ownerId=member['id']), token=jwt)
    assert project['ownerId'] == owner['id']
    pid = project['id']
    project_url = f'/api/projects/{pid}'
    tasks_url = project_url + '/tasks'
    req('Чужий ідентифікатор проєкту не дає доступу', 404, project_url, token=member_jwt)
    req('PUT чужого проєкту відхилено', 404, project_url, 'PUT', dict(name='Не має зберегтися'), token=member_jwt)
    req('Незареєстрований виконавець', 400, tasks_url, 'POST', dict(title='Робота', assignedUserId='missing'), token=jwt)
    req('Виконавець не є учасником', 400, tasks_url, 'POST', dict(title='Робота', assignedUserId=member['id']), token=jwt)
    req('Дата, що передує створенню проєкту', 400, tasks_url, 'POST', dict(title='Робота', dueDate='2000-01-01'), token=jwt)
    browser_login(owner_body)
    req('Cookie без анти-CSRF не дозволяє змінювати API', 400, '/api/projects', 'POST',
        dict(name='Не має зберегтися'), client=browser)
    html, _ = req('Сторінка деталей проєкту', 200, f'/Projects/Details/{pid}', client=browser, form=True)
    csrf = AntiForgery(html).value
    assert csrf
    req('Власник додає зареєстрованого учасника', 302, f'/Projects/AddMember/{pid}', 'POST',
        dict(email=member_body['email'], __RequestVerificationToken=csrf), client=browser, form=True)
    req('Учасник бачить спільний проєкт', 200, project_url, token=member_jwt)
    req('Учасник не може призначати завдання', 403, tasks_url, 'POST', dict(title='Недозволена дія'), token=member_jwt)
    req('Учасник не може змінити проєкт', 403, project_url, 'PUT', dict(name='Недозволена дія'), token=member_jwt)
    req('Учасник не може видалити проєкт', 403, project_url, 'DELETE', token=member_jwt)
    task, _ = req('Створення завдання з виконавцем', 201, tasks_url, 'POST',
                  dict(title='Перевірка API', assignedUserId=member['id']), token=jwt)
    task_url = f"{tasks_url}/{task['id']}"
    req('Виконавець читає своє завдання', 200, task_url, token=member_jwt)
    task, _ = req('Редагування завдання власником', 200, task_url, 'PUT',
                  dict(title='Змінене завдання', assignedUserId=member['id']), token=jwt)
    assert task['title'] == 'Змінене завдання'
    req('Виконавець змінює стан на виконано', 204, task_url + '/status', 'PATCH', dict(isCompleted=True), token=member_jwt)
    project, _ = req('Стан проєкту оновився до 100%', 200, project_url, token=jwt)
    assert project['completion'] == 100
    req('Власник оновлює метадані проєкту', 200, project_url, 'PUT', dict(name='Оновлено ' + suffix), token=jwt)
    req('Власник видаляє завдання', 204, task_url, 'DELETE', token=jwt)
    req('Видалене завдання недоступне', 404, task_url, token=jwt)
    req('Власник видаляє проєкт', 204, project_url, 'DELETE', token=jwt)
    req('Видалений проєкт недоступний', 404, project_url, token=jwt)
    if args.expiry:
        ttl = datetime.fromisoformat(owner_signed['expiresAt'].replace('Z', '+00:00')) - datetime.now(timezone.utc)
        wait = max(0, ttl.total_seconds() + 2)
        if wait > 70:
            raise AssertionError('Для перевірки строку потрібно Jwt__LifetimeMinutes=1.')
        time.sleep(wait)
        req('Прострочений справжній JWT відхилено', 401, '/api/projects', token=jwt)
    print(f'Успішно: {count} HTTP-перевірок.', flush=True)


if __name__ == '__main__':
    try:
        main()
    except (KeyError, socket.timeout, OSError, ValueError, AssertionError) as exc:
        raise SystemExit(f'Перевірка завершилась помилкою: {type(exc).__name__}: {exc if isinstance(exc, AssertionError) else "див. локальні журнали без секретів"}') from None
