(() => {
  const names = ['Default', 'Gaming', 'Just Chatting', 'Music'];
  const boxes = ['mixer', 'obsMixer', 'scenes', 'items', 'buttons'];
  let data = { current: 'Default', hidden: {} };
  let editing = false;
  try { data = JSON.parse(localStorage.getItem('layouts')) || data; } catch {}

  const style = document.createElement('style');
  style.textContent = `
    .layout-hidden { display:none !important; }
    .editing .layout-hidden { display:flex !important; opacity:.25; }
    .editing #mixer > *, .editing #obsMixer > * { outline:2px dashed #ffb84d; }
    .editing .strip * { pointer-events:none; }`;
  document.head.append(style);

  const bar = document.createElement('div');
  bar.className = 'row';
  bar.style.marginTop = '10px';
  const select = document.createElement('select');
  select.style.margin = '0';
  select.setAttribute('aria-label', 'Layout');
  for (const name of names) select.add(new Option(name + ' layout', name));
  select.value = data.current;
  const edit = document.createElement('button');
  edit.textContent = 'Edit layout';
  bar.append(select, edit);
  document.querySelector('nav').after(bar);

  const id = (box, item) => box + ':' + (item.querySelector('.name') || item).textContent;

  function apply() {
    const hidden = data.hidden[data.current] || [];
    for (const box of boxes)
      for (const item of document.getElementById(box).children)
        item.classList.toggle('layout-hidden', hidden.includes(id(box, item)));
  }

  function save() {
    try { localStorage.setItem('layouts', JSON.stringify(data)); } catch {}
    apply();
  }

  select.onchange = () => { data.current = select.value; save(); };

  edit.onclick = () => {
    editing = !editing;
    document.body.classList.toggle('editing', editing);
    edit.textContent = editing ? 'Done' : 'Edit layout';
  };

  // Ne menyren Edit, prekja fsheh ose shfaq elementin
  document.addEventListener('click', event => {
    if (!editing) return;
    for (const box of boxes) {
      const container = document.getElementById(box);
      let item = event.target;
      while (item && item.parentElement !== container) item = item.parentElement;
      if (!item) continue;
      event.preventDefault();
      event.stopPropagation();
      const list = data.hidden[data.current] ||= [];
      const key = id(box, item);
      const index = list.indexOf(key);
      if (index < 0) list.push(key); else list.splice(index, 1);
      save();
      return;
    }
  }, true);

  new MutationObserver(apply).observe(document.querySelector('main'), { childList: true, subtree: true });
  apply();
})();