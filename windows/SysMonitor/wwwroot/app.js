// 明細頁面：只負責繪製伺服器算好的列與送出操作。
const SEGMENT_COUNT = 9;
const token = location.hash.slice(1);
const rowsElement = document.getElementById('rows');
const pinnedElement = document.getElementById('pinned');
let pollTimer;
/** 送出設定期間忽略舊狀態，避免控制項跳回原值 */
let settingsVersion = 0;

async function api(path, body) {
  const response = await fetch(path, {
    method: body === undefined ? 'GET' : 'POST',
    headers: { 'X-SysMonitor-Token': token, 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!response.ok) throw new Error(`HTTP ${response.status}`);
  return response.status === 204 ? null : response.json();
}

function element(tag, className, text) {
  const node = document.createElement(tag);
  node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

function meter(row) {
  const node = element('div', 'meter');
  node.setAttribute('role', 'img');
  node.setAttribute('aria-label', row.accentIndex === null ? '無法讀取' : `色條 ${row.litCount} 階`);
  for (let index = SEGMENT_COUNT - 1; index >= 0; index -= 1) {
    node.append(element('i', index < row.litCount ? `bar b${index} lit` : `bar b${index}`));
  }
  return node;
}

function rowElement(row) {
  const node = element('section', 'row');
  const text = element('div', 'text');
  text.append(element('div', 'title', row.title), ...row.details.map((d) => element('div', 'detail', d)));
  const accent = row.accentIndex === null ? 'unreadable' : `a${row.accentIndex}`;
  node.append(meter(row), text, element('div', `value ${accent}`, row.value));
  return node;
}

function render(state) {
  if (state.rows.length === 0) {
    rowsElement.replaceChildren(element('p', 'message', '讀取中…'));
  } else {
    rowsElement.replaceChildren(...state.rows.map(rowElement));
  }
  pinnedElement.checked = state.isPinned;
  for (const name of ['refreshInterval', 'networkScaleMbps']) {
    const input = document.querySelector(`input[name="${name}"][value="${state[name]}"]`);
    if (input) input.checked = true;
  }
}

async function poll() {
  clearTimeout(pollTimer);
  const version = settingsVersion;
  let delay = 1000;
  try {
    const state = await api('/api/state');
    if (version === settingsVersion) {
      render(state);
      delay = state.rows.length === 0 ? 250 : state.refreshInterval * 1000;
    }
  } catch {
    rowsElement.replaceChildren(element('p', 'message', '無法連線到 SysMonitor，請從工作列圖示重新開啟。'));
  }
  pollTimer = setTimeout(poll, delay);
}

async function saveSetting(change) {
  settingsVersion += 1;
  try {
    await api('/api/settings', change);
  } finally {
    settingsVersion += 1;
    await poll();
  }
}

pinnedElement.addEventListener('change', () => saveSetting({ isPinned: pinnedElement.checked }));
for (const input of document.querySelectorAll('input[type="radio"]')) {
  input.addEventListener('change', () => saveSetting({ [input.name]: Number(input.value) }));
}
document.getElementById('close').addEventListener('click', () => api('/api/window/close', {}));
document.getElementById('quit').addEventListener('click', () => api('/api/quit-request', {}));
document.addEventListener('keydown', (event) => {
  if (event.ctrlKey && event.key.toLowerCase() === 'q') {
    event.preventDefault();
    api('/api/quit-request', {});
  }
});

poll();
