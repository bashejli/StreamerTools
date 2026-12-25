(() => {
  const bar = document.createElement('div');
  bar.style.cssText = 'margin-top:10px;text-align:center;color:#a9a3cf;font-weight:700';
  document.querySelector('header').after(bar);

  const show = (value, unit) => value > 0 ? Math.round(value) + unit : '–';

  async function update() {
    try {
      const response = await fetch('/stats?key=' + encodeURIComponent(location.hash.slice(1)));
      if (response.ok) {
        const s = await response.json();
        bar.textContent = `CPU ${show(s.cpuLoad, '%')} ${show(s.cpuTemp, '°C')} | ` +
          `GPU ${show(s.gpuLoad, '%')} ${show(s.gpuTemp, '°C')}`;
      }
    } catch {
      bar.textContent = '';
    }
    setTimeout(update, 2000);
  }
  update();
})();