import type { PluginMountContext } from '@lazytuihub/plugin-contract';

interface Note {
  readonly id: string;
  readonly title: string;
  readonly body: string;
  readonly updatedAt: string;
}

export function mount(container: HTMLElement, context: PluginMountContext) {
  const root = document.createElement('div');
  root.style.cssText = 'padding:24px;max-width:640px;display:flex;flex-direction:column;gap:16px;';

  const form = document.createElement('form');
  form.style.cssText = 'display:flex;flex-direction:column;gap:8px;';

  const titleInput = document.createElement('input');
  titleInput.placeholder = '笔记标题';
  titleInput.required = true;

  const bodyInput = document.createElement('textarea');
  bodyInput.placeholder = '笔记内容';
  bodyInput.rows = 3;

  const submitBtn = document.createElement('button');
  submitBtn.type = 'submit';
  submitBtn.textContent = '添加笔记';

  const list = document.createElement('ul');
  list.style.cssText =
    'list-style:none;padding:0;margin:0;display:flex;flex-direction:column;gap:8px;';

  form.append(titleInput, bodyInput, submitBtn);
  root.append(form, list);
  container.replaceChildren(root);

  async function refresh() {
    const notes = await context.api.fetchJson<Note[]>('notes');
    const items = notes.map((note) => {
      const li = document.createElement('li');
      li.style.cssText =
        'display:flex;justify-content:space-between;align-items:start;gap:12px;padding:12px;border:1px solid #8884;border-radius:6px;';

      const content = document.createElement('div');
      const title = document.createElement('strong');
      title.textContent = note.title;
      const body = document.createElement('p');
      body.style.margin = '4px 0 0';
      body.textContent = note.body;
      content.append(title, body);

      const removeBtn = document.createElement('button');
      removeBtn.type = 'button';
      removeBtn.textContent = '删除';
      removeBtn.addEventListener('click', () => {
        void deleteNote(note.id);
      });

      li.append(content, removeBtn);
      return li;
    });
    list.replaceChildren(...items);
  }

  async function deleteNote(id: string) {
    try {
      await context.api.fetchJson(`notes/${encodeURIComponent(id)}`, { method: 'DELETE' });
      await refresh();
    } catch (error) {
      context.notify({
        tone: 'negative',
        title: error instanceof Error ? error.message : '删除失败',
      });
    }
  }

  async function createNote() {
    try {
      await context.api.fetchJson<Note>('notes', {
        method: 'POST',
        body: JSON.stringify({ title: titleInput.value, body: bodyInput.value }),
      });
      titleInput.value = '';
      bodyInput.value = '';
      context.notify({ tone: 'positive', title: '已添加笔记' });
      await refresh();
    } catch (error) {
      context.notify({
        tone: 'negative',
        title: error instanceof Error ? error.message : '添加失败',
      });
    }
  }

  form.addEventListener('submit', (event) => {
    event.preventDefault();
    void createNote();
  });

  void refresh().catch((error: unknown) => {
    if (context.signal.aborted) {
      return;
    }
    context.notify({
      tone: 'negative',
      title: error instanceof Error ? error.message : '加载失败',
    });
  });

  return () => container.replaceChildren();
}
