/* The round as a twig: every answer is a leaf, a wrong one stays an empty outline, a new word is a bud. At the end the leaves of the round make a wreath;
   the start page has the same wreath for the goal of the day. Decoration that says something: the numbers stand beside it as text.
   A leaf is 'right', 'almost', 'wrong', 'new' or 'open' (still to come). */
const NS = 'http://www.w3.org/2000/svg';

function shape(name, attributes) {
  const node = document.createElementNS(NS, name);
  for (const [key, value] of Object.entries(attributes)) { node.setAttribute(key, value); }
  return node;
}

/** A leaf from its stalk at 0,0 to the right. */
const outline = l => `M0 0C${0.2 * l} ${-0.36 * l} ${0.68 * l} ${-0.4 * l} ${l} 0C${0.68 * l} ${0.2 * l} ${0.24 * l} ${0.24 * l} 0 0Z`;

function leaf(kind, length, delay = 0) {
  const place = shape('g', { class: 'ml-leaf-place' });
  const body = kind === 'new' ? shape('circle', { r: Math.max(2.5, length * 0.16), cx: length * 0.3 }) : shape('path', { d: outline(length) });
  body.setAttribute('class', `ml-leaf is-${kind}`);
  if (delay) { body.style.animationDelay = `${delay}ms`; }
  place.append(body);
  return place;
}

const put = (place, x, y, angle, flip) => { place.style.transform = `translate(${x.toFixed(1)}px, ${y.toFixed(1)}px) rotate(${angle.toFixed(1)}deg)${flip ? ' scaleY(-1)' : ''}`; };

/** The twig along the lower edge of the field. update(leaves, total): the leaves so far, how many places there are. */
export function vine(host) {
  const svg = shape('svg', { 'aria-hidden': 'true', focusable: 'false' });
  const track = shape('path', { class: 'ml-vine__track' });
  const stem = shape('path', { class: 'ml-vine__stem', pathLength: 1 });
  const crown = shape('g', {});
  svg.append(track, stem, crown);
  host.append(svg);
  let leaves = [];
  let total = 1;

  const wave = (x, width, height) => height * 0.5 + height * 0.1 * Math.sin((x / width) * Math.PI * 3.2 + 0.6);

  function draw() {
    const width = host.clientWidth;
    const height = host.clientHeight;
    if (!width || !height) { return; }
    svg.setAttribute('viewBox', `0 0 ${width} ${height}`);
    const points = Array.from({ length: 41 }, (_, i) => `${((width * i) / 40).toFixed(1)} ${wave((width * i) / 40, width, height).toFixed(1)}`);
    track.setAttribute('d', `M${points.join('L')}`);
    stem.setAttribute('d', `M${points.join('L')}`);
    const edge = Math.min(24, width * 0.05);
    const space = (width - 2 * edge) / total;
    const length = Math.max(12, Math.min(space * 1.3, height * 0.46));
    stem.style.strokeDashoffset = String(1 - (leaves.length ? Math.min(1, (edge + space * leaves.length) / width) : 0));
    while (crown.children.length > leaves.length) { crown.lastChild.remove(); }
    leaves.forEach((kind, i) => {
      let place = crown.children[i];
      const wanted = `${kind}:${Math.round(length)}`;
      if (place?.dataset.leaf !== wanted) {
        const fresh = leaf(kind, length);
        // only its size changed (another window, one more step): it does not grow again
        if (place?.dataset.leaf?.startsWith(`${kind}:`)) { fresh.firstChild.classList.add('is-still'); }
        fresh.dataset.leaf = wanted;
        if (place) { place.replaceWith(fresh); } else { crown.append(fresh); }
        place = fresh;
      }
      const x = edge + space * (i + 0.55);
      const slope = (Math.atan2(wave(x + 1, width, height) - wave(x - 1, width, height), 2) * 180) / Math.PI;
      const up = i % 2 === 0;
      put(place, x, wave(x, width, height), slope + (up ? -46 : 46), !up);
    });
  }

  new ResizeObserver(draw).observe(host);
  return { update(now, places) { leaves = now; total = Math.max(1, places); draw(); } };
}

/** The wreath: two branches from the bottom to the top, filled in pairs. Few leaves are drawn more than once, so it is always a wreath. */
export function wreath(kinds) {
  const times = Math.max(1, Math.ceil(16 / Math.max(1, kinds.length)));
  const all = kinds.flatMap(kind => new Array(times).fill(kind)).slice(0, 34);
  const svg = shape('svg', { viewBox: '0 0 200 200', 'aria-hidden': 'true', focusable: 'false', class: 'ml-wreath' });
  const radius = 76;
  const [from, to] = [14, 160]; // degrees from the bottom, on both sides
  const at = (side, degrees) => { const a = (degrees * Math.PI) / 180; return [100 + side * radius * Math.sin(a), 100 + radius * Math.cos(a)]; };
  for (const side of [-1, 1]) {
    const [x1, y1] = at(side, 4);
    const [x2, y2] = at(side, to);
    svg.append(shape('path', { class: 'ml-wreath__stem', d: `M${x1} ${y1}A${radius} ${radius} 0 0 ${side > 0 ? 0 : 1} ${x2} ${y2}` }));
  }

  const rows = Math.ceil(all.length / 2);
  const length = Math.max(18, Math.min(34, 330 / rows));
  all.forEach((kind, i) => {
    const side = i % 2 ? 1 : -1;
    const row = Math.floor(i / 2);
    const degrees = from + ((to - from) * (row + 0.3)) / rows;
    const [x, y] = at(side, degrees);
    const place = leaf(kind, length * (1 - 0.25 * (row / rows)), 60 + row * 45);
    // along the branch, by turns to the outside and to the inside
    const outside = row % 2 === 0;
    const along = side > 0 ? -degrees : degrees - 180;
    put(place, x, y, along + (outside === side > 0 ? 34 : -34), outside === side > 0);
    svg.append(place);
  });
  return svg;
}
