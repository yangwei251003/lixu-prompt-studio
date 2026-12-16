// Keep each round independently expandable. Return to the exact source link.
const rounds = Array.from(document.querySelectorAll('details[id]'));
for (const round of rounds) {
  const origin = document.querySelector('a[href="#' + round.id + '"]');
  if (!origin) continue;
  origin.id = 'row-' + round.id;
  origin.addEventListener('click', () => {
    round.open = true;
    round.querySelector('summary').focus();
  });
  const back = document.createElement('a');
  back.href = '#' + origin.id;
  back.textContent = '返回本轮指标';
  back.addEventListener('click', () => origin.focus());
  round.querySelector('summary').after(back);
  round.append(back.cloneNode(true));
}
const collapse = document.createElement('button');
collapse.textContent = '全部收起';
collapse.addEventListener('click', () => {
  document.querySelectorAll('details[open]').forEach(node => { node.open = false; });
});
document.querySelector('.scroll').after(collapse);
const initial = rounds.find(detail => '#' + detail.id === location.hash);
if (initial) initial.open = true;
