// Progressive enhancement: the article remains readable without JavaScript.
(() => {
  const article = document.querySelector('.article-body');
  const toc = document.querySelector('.article-toc');
  if (!article) return;

  // Keep wide tables independently scrollable rather than widening the page.
  for (const table of article.querySelectorAll('table')) {
    const wrapper = document.createElement('div');
    wrapper.className = 'table-scroll';
    // Only overflowed tables need an extra keyboard stop. Use the nearest
    // section heading to distinguish the scroll regions on long reference pages.
    const preceding = [...article.querySelectorAll('h2, h3')].filter(heading =>
      heading.compareDocumentPosition(table) & Node.DOCUMENT_POSITION_FOLLOWING);
    const section = preceding[preceding.length - 1];
    const name = table.caption?.textContent?.trim() || section?.textContent?.trim();
    table.before(wrapper);
    wrapper.append(table);
    const updateOverflow = () => {
      if (wrapper.scrollWidth > wrapper.clientWidth + 1) {
        wrapper.tabIndex = 0;
        wrapper.setAttribute('role', 'region');
        wrapper.setAttribute('aria-label', name ? `Scrollable table: ${name}` : 'Scrollable table');
      } else {
        wrapper.removeAttribute('tabindex');
        wrapper.removeAttribute('role');
        wrapper.removeAttribute('aria-label');
      }
    };
    updateOverflow();
    if ('ResizeObserver' in window) {
      const observer = new ResizeObserver(updateOverflow);
      observer.observe(wrapper);
      observer.observe(table);
    } else {
      window.addEventListener('resize', updateOverflow);
    }
  }
  if (!toc) return;
  const headings = [...article.querySelectorAll('h2[id], h3[id]')]
    .filter(heading => !heading.closest('aside, details, .article-checklist'));
  if (headings.filter(heading => heading.tagName === 'H2').length < 2) return;
  const list = toc.querySelector('.toc-links');
  let children = null;
  let parent = null;
  for (const heading of headings) {
    const item = document.createElement('li');
    const link = document.createElement('a');
    link.href = '#' + encodeURIComponent(heading.id);
    link.textContent = heading.textContent.trim();
    item.append(link);
    if (heading.tagName === 'H2') {
      list.append(item);
      parent = item;
      children = null;
    } else if (parent) {
      if (!children) {
        children = document.createElement('ul');
        parent.append(children);
      }
      children.append(item);
    } else {
      list.append(item);
    }
  }
  toc.hidden = false;

  // Keep the reading rail in view on wide screens; on smaller screens it is
  // a compact native disclosure that can be opened when needed.
  const wide = window.matchMedia('(min-width: 1280px)');
  const disclosure = toc.querySelector('details');
  const syncContents = () => { disclosure.open = wide.matches; };
  wide.addEventListener('change', syncContents);
  syncContents();
  const links = [...list.querySelectorAll('a')];
  let scheduled = false;
  const updateCurrent = () => {
    scheduled = false;
    const offset = (document.querySelector('.site-header')?.offsetHeight || 0) + 48;
    let index = -1;
    for (let i = 0; i < headings.length; i++) {
      if (headings[i].getBoundingClientRect().top <= offset) index = i;
      else break;
    }
    const scrollRoot = document.scrollingElement;
    if (scrollRoot && scrollRoot.scrollHeight > scrollRoot.clientHeight + 1 &&
        scrollRoot.scrollTop + scrollRoot.clientHeight >= scrollRoot.scrollHeight - 2) {
      index = headings.length - 1;
    }
    links.forEach((link, i) => {
      if (i === index) link.setAttribute('aria-current', 'location');
      else link.removeAttribute('aria-current');
    });
  };
  const onScroll = () => {
    if (!scheduled) {
      scheduled = true;
      requestAnimationFrame(updateCurrent);
    }
  };
  window.addEventListener('scroll', onScroll, { passive: true });
  window.addEventListener('resize', onScroll);
  updateCurrent();
})();


// GIF disclosures can start open. Closing removes the animated image.
// Respect a reader's reduced-motion preference on initial load.
(() => {
  document.querySelectorAll('[data-reference-animation]').forEach((panel) => {
    const summary = panel.querySelector('summary');
    const media = panel.querySelector('.reference-animation-media');
    const update = () => {
      media.replaceChildren();
      summary.textContent = `${panel.open ? 'Stop animation' : 'View animation'} — ${panel.dataset.label}`;
      if (!panel.open) return;
      const image = document.createElement('img');
      image.alt = panel.dataset.alt;
      image.referrerPolicy = 'no-referrer';
      image.addEventListener('error', () => {
        if (image.parentNode !== media) return;
        media.textContent = 'Animation unavailable. Use the credited source link below.';
      }, { once: true });
      media.appendChild(image);
      image.src = panel.dataset.src;
    };
    if (panel.open && window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
      panel.open = false;
      update();
    }
    panel.addEventListener('toggle', update);
    if (panel.open) update();
  });
})();
