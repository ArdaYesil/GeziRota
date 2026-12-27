'use strict';
const $ = (s, r = document) => r.querySelector(s), $$ = (s, r = document) => [...r.querySelectorAll(s)];
const money = v => v.toLocaleString('tr-TR', { minimumFractionDigits: v % 1 ? 2 : 0, maximumFractionDigits: 2 }) + ' ₺';
const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;

// Telefon menüsü
$('.menu-btn').onclick = e => { const open = $('#menu').classList.toggle('open'); e.currentTarget.setAttribute('aria-expanded', open); };

// Geri alınamayan işlemlerde onay
document.addEventListener('submit', e => {
  const form = e.target, by = e.submitter, text = by?.dataset.confirm ?? form.dataset.confirm;
  if (text && !form.dataset.ok) {
    e.preventDefault();
    const d = $('#sor'); $('p', d).textContent = text; d.showModal();
    $$('button', d).forEach(b => b.onclick = () => { d.close(); if (b.value === 'evet') { form.dataset.ok = 1; form.requestSubmit(by); delete form.dataset.ok; } });
    return;
  }
  // Bekletme yazısı ve çift gönderme engeli; düğmenin değeri gönderilsin diye sonraki adımda kapatılır
  if (by?.dataset.busy) setTimeout(() => { if (!e.defaultPrevented) { by.dataset.old = by.textContent; by.textContent = by.dataset.busy; $$('button', form).forEach(b => b.disabled = true); by.classList.add('busy'); } });
});
addEventListener('pageshow', e => { if (e.persisted) $$('.busy').forEach(b => { b.textContent = b.dataset.old; b.classList.remove('busy'); $$('button', b.form).forEach(x => x.disabled = false); }); });

// Arama kutusu
$$('[data-search]').forEach(f => {
  const [from, to] = [f.nereden, f.nereye], out = f.tarih, back = f.donus, gd = f.yon;
  $('.swap', f).onclick = () => { [from.value, to.value] = [to.value, from.value]; from.dispatchEvent(new Event('change')); };
  const dates = () => { back.min = out.value; if (back.value < out.value) back.value = out.value; };
  out.onchange = dates; back.onchange = () => { gd.checked = true; dates(); };
});
$$('[data-stay]').forEach(f => {
  const [a, b] = $$('input[type=date]', f);
  a.onchange = () => { if (!a.value) return; const d = new Date(a.value + 'T12:00'); d.setDate(d.getDate() + 1); const next = d.toISOString().slice(0, 10); b.min = next; if (b.value < next) b.value = next; };
});

// Ana sayfadaki harita: seçilen iki şehir arasında rota
const map = $('[data-map]');
if (map) {
  const f = $('[data-search]'), arc = $('.arc', map), plane = $('.plane', map); let run = 0;
  const draw = () => {
    const [a, b] = [f.nereden, f.nereye].map(s => $(`.dot[data-id="${s.value}"]`, map));
    $$('.dot', map).forEach(d => d.classList.toggle('on', d === a || d === b));
    const id = ++run; plane.style.opacity = 0; arc.setAttribute('d', '');
    if (!a || !b || a === b) return;
    const [x1, y1, x2, y2] = [a.dataset.x, a.dataset.y, b.dataset.x, b.dataset.y].map(Number), len = Math.hypot(x2 - x1, y2 - y1);
    arc.setAttribute('d', `M${x1} ${y1}Q${(x1 + x2) / 2} ${(y1 + y2) / 2 - len * .28} ${x2} ${y2}`);
    const total = arc.getTotalLength(); let start;
    const at = t => { const p = arc.getPointAtLength(total * t), q = arc.getPointAtLength(total * Math.min(1, t + .01)), r = arc.getPointAtLength(total * Math.max(0, t - .01)); plane.setAttribute('transform', `translate(${p.x} ${p.y}) rotate(${Math.atan2(q.y - r.y, q.x - r.x) * 180 / Math.PI})`); };
    plane.style.opacity = 1; if (calm) return at(.5);
    const step = now => { if (id !== run) return; start ??= now; const t = Math.min(1, (now - start) / 1800); at(.9 * (t < .5 ? 2 * t * t : 1 - (2 - 2 * t) ** 2 / 2)); if (t < 1) requestAnimationFrame(step); };
    at(0); requestAnimationFrame(step);
  };
  // Havalimanı yoksa ya da iller uçuş için çok yakınsa (yaklaşık 250 km) otobüse geçilir
  const pickMode = () => {
    const [a, b] = [f.nereden, f.nereye].map(s => $(`.dot[data-id="${s.value}"]`, map));
    const plane = $('input[value="Uçak"]', f), bus = $('input[value="Otobüs"]', f);
    if (a && b && plane.checked && (a.dataset.air !== '1' || b.dataset.air !== '1' || Math.hypot(a.dataset.x - b.dataset.x, a.dataset.y - b.dataset.y) < 130)) bus.checked = true;
  };
  const changed = () => { pickMode(); draw(); };
  f.nereden.addEventListener('change', changed); f.nereye.addEventListener('change', changed);
  $$('.dot', map).forEach(d => d.onclick = () => { if (d.dataset.id === f.nereden.value) return; f.nereye.value = d.dataset.id; changed(); });
  draw();
}
// Fotoğraf gelmezse renkli zemin görünsün
$$('img').forEach(i => { const hide = () => i.style.visibility = 'hidden'; if (i.complete && !i.naturalWidth && i.currentSrc) hide(); i.onerror = hide; });

// Gidiş-dönüş eşleştirme
$$('[data-pair="1"]').forEach(f => {
  const text = $('.pairbar p', f), btn = $('.pairbar .btn', f), n = +f.kisi.value;
  const update = () => {
    const [a, b] = ['gidis', 'donus'].map(k => $(`input[name=${k}]:checked`, f));
    const late = a && b && b.dataset.from < a.dataset.to;
    btn.disabled = !a || !b || late;
    text.textContent = late ? 'Dönüş, gidiş seferi varmadan kalkıyor. Daha geç bir dönüş seç.' : a && b ? `Gidiş ${a.dataset.name}, dönüş ${b.dataset.name}. Toplam ${money((+a.dataset.price + +b.dataset.price) * n)} (${n} yolcu)` : a ? 'Şimdi dönüş seferini seç.' : b ? 'Şimdi gidiş seferini seç.' : 'Bir gidiş ve bir dönüş seferi seç.';
  };
  f.addEventListener('change', update); update();
});

// Sonradan yüklenen parçalar (hava durumu, yer tanıtımı)
const load = async (url, box) => { try { const r = await fetch(url); if (!r.ok) throw 0; box.innerHTML = await r.text(); } catch { box.textContent = 'Bilgi şu an alınamadı. Biraz sonra yeniden dene.'; } };
$$('[data-load]').forEach(b => load(b.dataset.load, b));
document.addEventListener('click', e => {
  const day = e.target.closest('.w-day'), spot = e.target.closest('[data-fragment]');
  if (day) { const box = day.closest('.weather'), open = day.getAttribute('aria-expanded') !== 'true'; $$('.w-day', box).forEach(d => d.setAttribute('aria-expanded', d === day && open)); $$('.w-hours', box).forEach(h => h.hidden = !(open && h.dataset.hours === day.dataset.day)); }
  if (spot) { $$('.spot').forEach(s => s.setAttribute('aria-pressed', s === spot)); const box = document.getElementById(spot.dataset.target); box.innerHTML = '<p class="muted">Yükleniyor…</p>'; load(spot.dataset.fragment, box).then(() => { if (innerWidth < 960) box.scrollIntoView({ block: 'nearest' }); }); }
});

// Şifre kuralları
$$('[data-rules]').forEach(i => { const list = i.closest('form').querySelector('.rules'); i.oninput = () => { const v = i.value, ok = { len: v.length >= 6, letter: /\p{L}/u.test(v), digit: /\d/.test(v) }; $$('li', list).forEach(l => l.classList.toggle('met', ok[l.dataset.rule])); }; });

// Koltuk seçimi
$$('[data-seats]').forEach(box => {
  const count = +box.dataset.count, text = $('.picked', box); let order = $$('input:checked', box);
  const show = () => { const names = order.map(i => i.value); text.textContent = names.length ? `${names.join(', ')} seçildi${names.length < count ? `, ${count - names.length} koltuk daha seç` : ''}` : `${count} koltuk seç`; };
  const wagon = n => { $$('[data-cabin]', box).forEach(c => c.hidden = c.dataset.cabin !== n); $$('[data-wagon]', box).forEach(b => b.setAttribute('aria-pressed', b.dataset.wagon === n)); };
  $$('[data-wagon]', box).forEach(b => b.onclick = () => wagon(b.dataset.wagon));
  box.addEventListener('change', e => { const i = e.target; if (i.type !== 'checkbox') return; if (i.checked) { order.push(i); if (order.length > count) order.shift().checked = false; } else order = order.filter(x => x !== i); show(); });
  $('[data-auto]', box).onclick = () => { order.forEach(i => i.checked = false); order = box.dataset.suggest.split(',').map(s => $(`input[value="${s}"]`, box)).filter(Boolean); order.forEach(i => i.checked = true); if (order[0]) { const c = order[0].closest('[data-cabin]'); if ($('[data-wagon]', box)) wagon(c.dataset.cabin); const s = $('.scroll', box); s.scrollTop += order[0].getBoundingClientRect().top - s.getBoundingClientRect().top - 120; } show(); };
  show();
});

// Ödeme formu
const pay = $('[data-checkout]');
if (pay) {
  const card = $('[data-card]', pay), value = $('[data-card-value]', pay), brand = $('[data-brand]', pay); let digits = '';
  // Yalnızca ilk 4 ve son 4 hane görünür; numara sayfada saklanmaz
  const brandOf = d => /^3[47]/.test(d) ? 'Amex' : /^(9792|65)/.test(d) ? 'Troy' : /^4/.test(d) ? 'Visa' : /^5[1-5]/.test(d) || (d.length >= 4 && +d.slice(0, 4) >= 2221 && +d.slice(0, 4) <= 2720) ? 'Mastercard' : '';
  const drawCard = () => {
    const b = brandOf(digits), len = b === 'Amex' ? 15 : 16; digits = digits.slice(0, len);
    const m = [...digits].map((c, i) => i < 4 || i >= len - 4 ? c : '•').join('');
    card.value = b === 'Amex' ? [m.slice(0, 4), m.slice(4, 10), m.slice(10)].filter(Boolean).join(' ') : (m.match(/.{1,4}/g) ?? []).join(' ');
    value.value = digits; brand.textContent = b;
  };
  card.addEventListener('beforeinput', e => {
    e.preventDefault(); const all = card.selectionStart === 0 && card.selectionEnd === card.value.length && card.value;
    if (e.inputType.startsWith('delete')) digits = all ? '' : digits.slice(0, -1);
    else digits = (all ? '' : digits) + (e.data ?? e.dataTransfer?.getData('text') ?? '').replace(/\D/g, '');
    drawCard();
  });
  card.addEventListener('input', drawCard);
  const exp = $('[data-expiry]', pay);
  exp.oninput = e => { let d = exp.value.replace(/\D/g, ''); if (e.inputType?.startsWith('delete')) return; if (/^[2-9]/.test(d) || /^1[3-9]/.test(d)) d = '0' + d; if (d.length > 4 && d.slice(2, 4) === '20') d = d.slice(0, 2) + d.slice(4); exp.value = d.length >= 2 ? d.slice(0, 2) + '/' + d.slice(2, 4) : d; };
  exp.maxLength = 7;
  pay.Cvv.oninput = () => pay.Cvv.value = pay.Cvv.value.replace(/\D/g, '').slice(0, 3);
  const total = $('[data-total-text]'), feeLine = $('[data-fee-line]');
  const update = () => {
    const byCard = pay.Method.value === 'kart', p = $('input[name=Installments]:checked', pay);
    $$('[data-method]', pay).forEach(d => d.hidden = d.dataset.method !== pay.Method.value);
    total.textContent = byCard ? p.dataset.total : total.dataset.plain; feeLine.hidden = !(byCard && p.dataset.fee); $('[data-fee-text]').textContent = p.dataset.fee;
  };
  pay.addEventListener('change', update); update();
  const err = $('.note.bad', pay); if (err) err.scrollIntoView({ block: 'center' });
}

// AI sohbeti
const chat = $('#sohbet-form');
if (chat) {
  const box = $('#sohbet'), lines = [];
  const add = (cls, text) => { const d = document.createElement('div'); d.className = 'msg ' + cls; d.textContent = text; box.append(d); d.scrollIntoView({ block: 'end' }); return d; };
  chat.onsubmit = async e => {
    e.preventDefault(); const text = chat.mesaj.value.trim(), btn = $('button', chat); if (!text || btn.disabled) return;
    chat.mesaj.value = ''; btn.disabled = true; lines.push({ role: 'user', text }); add('me', text); const wait = add('ai wait', 'Yazıyor…');
    try {
      const r = await fetch('/asistan', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF': $('input[name=__RequestVerificationToken]', chat).value }, body: JSON.stringify(lines) });
      if (!r.ok) throw 0; const a = await r.json(); if (a.error) throw a.error;
      lines.push({ role: 'model', text: a.text }); wait.className = 'msg ai'; wait.innerHTML = a.html;
    } catch (x) { lines.pop(); chat.mesaj.value = text; wait.className = 'msg ai bad-text'; wait.textContent = typeof x === 'string' ? x : 'Yanıt alınamadı. Yeniden göndermeyi dene.'; }
    btn.disabled = false; chat.mesaj.focus(); wait.scrollIntoView({ block: 'nearest' });
  };
}
