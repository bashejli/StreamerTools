(() => {
  const tab = document.createElement('button');
  tab.dataset.tab = 'chat';
  tab.textContent = 'Chat';
  document.querySelector('nav').append(tab);

  const section = document.createElement('section');
  section.id = 'chat';
  section.hidden = true;
  section.innerHTML = `
    <h2>YouTube chat</h2>
    <input class="field" placeholder="Paste the live video link">
    <button class="big">Connect chat</button>
    <p></p>
    <div></div>`;
  document.querySelector('main').append(section);

  const [input, button, status, list] = section.querySelectorAll('input, button, p, div');
  const url = '/chat?key=' + encodeURIComponent(location.hash.slice(1));

  const tabs = document.querySelectorAll('nav button');
  tabs.forEach(b => b.onclick = () => tabs.forEach(n => {
    n.classList.toggle('active', n === b);
    document.getElementById(n.dataset.tab).hidden = n !== b;
  }));

  button.onclick = () =>
    fetch(url + '&video=' + encodeURIComponent(input.value), { method: 'POST' });

  let last = '';
  async function update() {
    try {
      const chat = await (await fetch(url)).json();
      status.textContent = chat.status;
      const json = JSON.stringify(chat.messages);
      if (json !== last) {
        last = json;
        list.replaceChildren(...chat.messages.slice().reverse().map(m => {
          const row = document.createElement('p');
          const author = document.createElement('b');
          author.textContent = m.author + ': ';
          row.append(author, m.text);
          return row;
        }));
      }
    } catch {
      status.textContent = 'Disconnected';
    }
    setTimeout(update, 2000);
  }
  update();
})();