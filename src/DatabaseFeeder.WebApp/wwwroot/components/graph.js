import { createEntityCard, updateCardCounts } from './entity-card.js';
import { renderConnections, svgElement, curve, portPoint } from './graph-connections.js';

export function createGraph(viewport, callbacks) {
  const canvas = document.createElement('div');
  canvas.className = 'graph-canvas';
  const svg = svgElement('svg');
  svg.classList.add('graph-lines');
  canvas.append(svg);
  viewport.replaceChildren(canvas);
  let plan, options, gesture;
  const redrawLines = () => renderConnections(svg, canvas, plan, options.edge, callbacks.onEdge);
  const point = event => {
    const rect = canvas.getBoundingClientRect();
    return { x: event.clientX - rect.left, y: event.clientY - rect.top };
  };
  const resize = () => {
    canvas.style.width = `${Math.max(viewport.clientWidth, ...[...plan.tables.values()].map(table => table.position.x + 300))}px`;
    canvas.style.height = `${Math.max(viewport.clientHeight, ...[...canvas.querySelectorAll('.entity-card')].map(card => card.offsetTop + card.offsetHeight + 80))}px`;
  };
  viewport.addEventListener('pointerdown', event => {
    if (event.button !== 0 || !plan) return;
    const port = event.target.closest('.port');
    const card = event.target.closest('.entity-card');
    if (port && !options.busy && !port.disabled) {
      gesture = { kind: 'link', port };
      event.preventDefault();
    } else if (card && event.target.closest('[data-drag-handle]') && event.target.type !== 'checkbox' && !options.busy) {
      gesture = { kind: 'move', card, start: point(event), position: { ...plan.tables.get(card.dataset.entity).position } };
      event.preventDefault();
    } else if (event.target === canvas || event.target === svg) {
      gesture = { kind: 'pan', x: event.clientX, y: event.clientY, left: viewport.scrollLeft, top: viewport.scrollTop };
      viewport.classList.add('panning');
    } else return;
    viewport.setPointerCapture(event.pointerId);
  });
  viewport.addEventListener('pointermove', event => {
    if (!gesture) return;
    if (gesture.kind === 'pan') {
      viewport.scrollLeft = gesture.left - event.clientX + gesture.x;
      viewport.scrollTop = gesture.top - event.clientY + gesture.y;
    } else if (gesture.kind === 'move') {
      const current = point(event);
      const position = plan.tables.get(gesture.card.dataset.entity).position;
      position.x = Math.min(100000, Math.max(0, gesture.position.x + current.x - gesture.start.x));
      position.y = Math.min(100000, Math.max(0, gesture.position.y + current.y - gesture.start.y));
      gesture.card.style.left = `${position.x}px`;
      gesture.card.style.top = `${position.y}px`;
      resize();
      redrawLines();
    } else {
      redrawLines();
      const start = portPoint(canvas, gesture.port.dataset.entity, gesture.port.dataset.property);
      const draft = svgElement('path');
      draft.setAttribute('class', 'connection draft');
      draft.setAttribute('d', gesture.port.dataset.primary === 'true' ? curve(point(event), start) : curve(start, point(event)));
      svg.append(draft);
    }
  });
  const finish = event => {
    if (!gesture) return;
    const current = gesture;
    gesture = null;
    viewport.classList.remove('panning');
    if (viewport.hasPointerCapture(event.pointerId)) viewport.releasePointerCapture(event.pointerId);
    if (current.kind === 'link' && event.type === 'pointerup') {
      const target = document.elementFromPoint(event.clientX, event.clientY)?.closest('.port');
      if (target && !target.disabled && target.dataset.primary !== current.port.dataset.primary) {
        const child = current.port.dataset.primary === 'true' ? target : current.port;
        const parent = current.port.dataset.primary === 'true' ? current.port : target;
        callbacks.onConnect(child.dataset.entity, child.dataset.property, parent.dataset.entity);
      }
    } else if (current.kind === 'move' && event.type === 'pointerup') {
      callbacks.onOpen(current.card.dataset.entity);
    }
    redrawLines();
  };
  viewport.addEventListener('pointerup', finish);
  viewport.addEventListener('pointercancel', finish);
  new ResizeObserver(() => { if (plan) { resize(); redrawLines(); } }).observe(viewport);
  return {
    render(nextPlan, nextOptions) {
      plan = nextPlan; options = nextOptions;
      canvas.replaceChildren(svg, ...plan.entities.map(entity => createEntityCard(entity, plan.tables.get(entity.id),
        options.active === entity.id, options.busy, callbacks.onSelect, callbacks.onOpen, plan)));
      resize(); redrawLines(); updateCardCounts(canvas, plan);
    },
    refresh() { redrawLines(); updateCardCounts(canvas, plan); },
    resetView() { viewport.scrollTo({ left: 0, top: 0, behavior: 'instant' }); },
    focus(id) {
      const card = [...canvas.querySelectorAll('.entity-card')].find(card => card.dataset.entity === id);
      if (card) viewport.scrollTo({ left: Math.max(0, card.offsetLeft - (viewport.clientWidth - card.offsetWidth) / 2),
        top: Math.max(0, card.offsetTop - (viewport.clientHeight - card.offsetHeight) / 2), behavior: 'smooth' });
    }
  };
}

