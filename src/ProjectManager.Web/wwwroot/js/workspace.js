'use strict';
(() => {
  const byId = id => document.getElementById(id);
  const workspace = byId('pm-workspace');
  if (!workspace) return;
  const csrf = workspace.querySelector('input[name="__RequestVerificationToken"]').value;
  const status = byId('pm-status');
  const projectList = byId('project-items');
  const taskList = byId('task-items');
  const editor = byId('pm-editor');
  const form = byId('pm-edit-form');
  const userId = workspace.dataset.userId;
  let projects = [];
  let tasks = [];
  let selected = null;
  let editing = null;
  let requestVersion = 0;
  const setStatus = (text, error = false) => {
    status.textContent = text;
    status.dataset.error = String(error);
  };
  async function api(path, method = 'GET', payload) {
    const headers = { Accept: 'application/json' };
    if (method !== 'GET') headers['X-CSRF-TOKEN'] = csrf;
    if (payload !== undefined) headers['Content-Type'] = 'application/json';
    const response = await fetch(path, {
      method,
      credentials: 'same-origin',
      redirect: 'manual',
      headers,
      body: payload === undefined ? undefined : JSON.stringify(payload)
    });
    if (response.status === 401 || response.type === 'opaqueredirect')
      throw new Error('Сеанс завершився. Увійдіть знову.');
    if (response.status === 403)
      throw new Error('У вас немає дозволу на цю дію.');
    if (!response.ok) {
      const problem = await response.json().catch(() => ({}));
      const messages = Object.values(problem.errors || {}).flat().filter(s => typeof s === 'string');
      throw new Error(messages.join(' ') || {
        400: 'Перевірте введені дані.',
        404: 'Запис не знайдено або він вам недоступний.',
        409: 'Конфлікт під час збереження. Оновіть список.'
      }[response.status] || 'Не вдалося виконати запит.');
    }
    return response.status === 204 ? null : response.json();
  }
  const node = (tag, text, klass) => {
    const el = document.createElement(tag);
    if (text) el.textContent = text;
    if (klass) el.className = klass;
    return el;
  };
  const button = (text, onClick, klass = 'btn-outline-secondary') => {
    const el = node('button', text, 'btn btn-sm ' + klass);
    el.type = 'button';
    el.addEventListener('click', onClick);
    return el;
  };
  const empty = (target, text) => target.append(node('p', text, 'pm-empty'));
  const projectPath = id => '/api/projects/' + encodeURIComponent(id);
  const tasksPath = id => projectPath(id) + '/tasks';
  const taskPath = (projectId, id) => tasksPath(projectId) + '/' + encodeURIComponent(id);
  function renderProjects() {
    projectList.replaceChildren();
    const search = byId('project-search').value.trim().toLocaleLowerCase('uk');
    const found = projects.filter(p =>
      (p.name + ' ' + (p.description || '')).toLocaleLowerCase('uk').includes(search));
    if (!found.length) empty(projectList, 'Проєктів не знайдено.');
    for (const project of found) {
      const row = node('article', '', 'pm-item' + (selected === project.id ? ' pm-selected' : ''));
      const title = button(project.name, () => loadTasks(project.id), 'btn-link pm-item-name px-0');
      title.setAttribute('aria-pressed', String(selected === project.id));
      const actions = node('div', '', 'pm-actions');
      if (project.ownerId === userId) actions.append(
        button('Редагувати', () => showEditor('project', project)),
        button('Видалити', () => removeProject(project), 'btn-outline-danger')
      );
      row.append(title, actions);
      projectList.append(row);
    }
  }
  function renderTasks() {
    taskList.replaceChildren();
    const filter = byId('task-filter').value;
    const found = tasks.filter(t => filter === 'all' || t.isCompleted === (filter === 'completed'));
    if (!found.length) empty(taskList, selected === null ? 'Виберіть проєкт.' : 'Немає завдань для цього фільтра.');
    for (const task of found) {
      const row = node('article', '', 'pm-item');
      const summary = node('div');
      summary.append(node('div', task.title, 'pm-item-name'));
      const date = task.dueDate ? ' · ' + new Date(task.dueDate).toLocaleDateString('uk-UA') : '';
      summary.append(node('small', (task.isCompleted ? 'Виконано' : 'Активне') + date));
      const actions = node('div', '', 'pm-actions');
      const isOwner = projects.find(p => p.id === selected)?.ownerId === userId;
      if (isOwner || task.assignedUserId === userId) {
        actions.append(button(task.isCompleted ? 'Повернути в роботу' : 'Позначити виконаним',
          () => setTaskStatus(task), 'btn-outline-success'));
      }
      if (isOwner) actions.append(
        button('Редагувати', () => showEditor('task', task)),
        button('Видалити', () => removeTask(task), 'btn-outline-danger')
      );
      row.append(summary, actions);
      taskList.append(row);
    }
  }
  async function loadProjects() {
    setStatus('Завантаження проєктів…');
    try {
      projects = await api('/api/projects');
      if (!projects.some(p => p.id === selected)) {
        ++requestVersion;
        selected = null;
        tasks = [];
        byId('task-heading').textContent = 'Завдання';
        byId('new-task').disabled = true;
      }
      renderProjects();
      renderTasks();
      setStatus('');
    } catch (error) {
      setStatus(error.message, true);
    }
  }
  async function loadTasks(projectId) {
    const version = ++requestVersion;
    selected = projectId;
    tasks = [];
    byId('task-heading').textContent = projects.find(p => p.id === selected)?.name || 'Завдання';
    byId('new-task').disabled = projects.find(p => p.id === selected)?.ownerId !== userId;
    renderProjects();
    taskList.replaceChildren();
    empty(taskList, 'Завантаження завдань…');
    setStatus('');
    try {
      const records = await api(tasksPath(projectId));
      if (version !== requestVersion) return;
      tasks = records;
      renderTasks();
    } catch (error) {
      if (version !== requestVersion) return;
      taskList.replaceChildren();
      empty(taskList, 'Список завдань недоступний.');
      setStatus(error.message, true);
    }
  }
  function showEditor(kind, item) {
    editing = { kind, item, projectId: selected };
    form.reset();
    byId('editor-error').textContent = '';
    const isTask = kind === 'task';
    byId('editor-title').textContent = isTask ?
      (item ? 'Редагувати завдання' : 'Нове завдання') :
      (item ? 'Редагувати проєкт' : 'Новий проєкт');
    byId('entry-task-fields').hidden = !isTask;
    byId('entry-title').value = isTask ? (item?.title || '') : (item?.name || '');
    byId('entry-description').value = item?.description || '';
    byId('entry-due').value = item?.dueDate?.slice(0, 10) || '';
    byId('entry-completed').checked = item?.isCompleted || false;
    editor.showModal();
  }
  byId('close-editor').addEventListener('click', () => editor.close());
  form.addEventListener('submit', async event => {
    event.preventDefault();
    const { kind, item, projectId } = editing;
    const title = byId('entry-title').value.trim();
    if (!title) {
      byId('editor-error').textContent = 'Введіть назву.';
      return;
    }
    const description = byId('entry-description').value.trim();
    const isTask = kind === 'task';
    const path = isTask ?
      (item ? taskPath(projectId, item.id) : tasksPath(projectId)) :
      (item ? projectPath(item.id) : '/api/projects');
    const data = isTask ?
      { title, description, dueDate: byId('entry-due').value || null,
        isCompleted: byId('entry-completed').checked, assignedUserId: item?.assignedUserId || null } :
      { name: title, description };
    const submit = form.querySelector('button[type="submit"]');
    submit.disabled = true;
    byId('editor-error').textContent = '';
    try {
      await api(path, item ? 'PUT' : 'POST', data);
      editor.close();
      if (isTask && selected === projectId) await loadTasks(projectId);
      else await loadProjects();
      if (status.dataset.error !== 'true') setStatus('Зміни збережено.');
    } catch (error) {
      byId('editor-error').textContent = error.message;
    } finally {
      submit.disabled = false;
    }
  });
  async function removeProject(project) {
    if (!window.confirm('Видалити проєкт і всі його завдання?')) return;
    try {
      await api(projectPath(project.id), 'DELETE');
      await loadProjects();
      if (status.dataset.error !== 'true') setStatus('Проєкт видалено.');
    } catch (error) { setStatus(error.message, true); }
  }
  async function setTaskStatus(task) {
    const projectId = selected;
    try {
      await api(taskPath(projectId, task.id) + '/status', 'PATCH', { isCompleted: !task.isCompleted });
      if (selected === projectId) await loadTasks(projectId);
      if (status.dataset.error !== 'true') setStatus('Статус завдання змінено.');
    } catch (error) { setStatus(error.message, true); }
  }
  async function removeTask(task) {
    if (!window.confirm('Видалити завдання?')) return;
    const projectId = selected;
    try {
      await api(taskPath(projectId, task.id), 'DELETE');
      if (selected === projectId) await loadTasks(projectId);
      if (status.dataset.error !== 'true') setStatus('Завдання видалено.');
    } catch (error) { setStatus(error.message, true); }
  }
  byId('project-search').addEventListener('input', renderProjects);
  byId('task-filter').addEventListener('change', renderTasks);
  byId('new-project').addEventListener('click', () => showEditor('project', null));
  byId('new-task').addEventListener('click', () => showEditor('task', null));
  renderTasks();
  void loadProjects();
})();
