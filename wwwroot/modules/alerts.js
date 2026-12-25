(() => {
  const types = {
    superChatEvent: 'Super Chat',
    superStickerEvent: 'Super Sticker',
    newSponsorEvent: 'New member',
    memberMilestoneChatEvent: 'Member milestone',
    membershipGiftingEvent: 'Gifted memberships'
  };
  const url = '/chat?key=' + encodeURIComponent(location.hash.slice(1));
  const seen = new Set();
  let first = true;

  const box = document.createElement('div');
  box.style.cssText = 'position:fixed;left:12px;right:12px;bottom:calc(12px + env(safe-area-inset-bottom));z-index:9';
  box.setAttribute('role', 'status');
  document.body.append(box);

  function show(label, message) {
    const card = document.createElement('div');
    card.style.cssText = 'margin-top:8px;padding:14px;border-radius:14px;background:#ffb84d;color:#241600';
    const title = document.createElement('b');
    title.textContent = `${label}: ${message.author}`;
    const text = document.createElement('div');
    text.textContent = message.text;
    card.append(title, text);
    card.onclick = () => card.remove();
    box.append(card);
    navigator.vibrate?.([120, 60, 120]);
    setTimeout(() => card.remove(), 8000);
  }

  async function update() {
    try {
      const chat = await (await fetch(url)).json();
      for (const message of chat.messages) {
        if (seen.has(message.id)) continue;
        seen.add(message.id);
        if (!first && types[message.type]) show(types[message.type], message);
      }
      first = false;
    } catch {}
    setTimeout(update, 2000);
  }
  update();
})();