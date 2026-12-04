import { createEntityCard, updateCardCounts } from './entity-card.js';
import { renderConnections, svgElement, curve, portPoint } from './graph-connections.js';
import { CardLayout } from '../constants.js';

const MAIN_BUTTON = 0;

export function createGraph(viewport, callbacks) {
  const canvas = document.createElement('div');
  canvas.className = 'graph-canvas';
  const svg = svgElement('svg');
  svg.classList.add('graph-lines');
  canvas.append(svg);
  viewport.replaceChildren(canvas);
  let plan, options, gesture;
  const redrawLines = () => renderConnections(svg, canvas, plan, options.edge, callbacks.onEdge);
  const canvasPoint = event => {
    const rect = canvas.getBoundingClientRect();
    return { x: event.clientX - rect.left, y: event.clientY - rect.top };
  };
  const resizeCanvas = () => {
    canvas.style.width = `${Math.max(viewport.clientWidth, ...[...plan.tables.values()].map(table => table.position.x + CardLayout.CardWidth))}px`;
    canvas.style.height = `${Math.max(viewport.clientHeight, ...[...canvas.querySelectorAll('.entity-card')].map(card => card.offsetTop + card.offsetHeight + CardLayout.CanvasPadding))}px`;
  };
  viewport.addEventListener('pointerdown', event => {
    if (event.button !== MAIN_BUTTON || !plan) return;
    const port = event.target.closest('.port');
    const isLinkStart = () => port && !port.disabled;
    const isCardDrag = () => event.target.closest('[data-drag-handle]') && event.target.type !== 'checkbox';
    const isBackground = () => event.target === canvas || event.target === svg;
    if (isLinkStart()) {
      gesture = { kind: 'link', port };
      event.preventDefault();
    } else if (isCardDrag()) {
      const card = event.target.closest('.entity-card');
      gesture = { kind: 'move', card, start: canvasPoint(event), position: { ...plan.tables.get(card.dataset.entity).position } };
      event.preventDefault();
    } else if (isBackground()) {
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
      const current = canvasPoint(event);
      const position = plan.tables.get(gesture.card.dataset.entity).position;
      position.x = Math.max(0, gesture.position.x + current.x - gesture.start.x);
      position.y = Math.max(0, gesture.position.y + current.y - gesture.start.y);
      gesture.card.style.left = `${position.x}px`;
      gesture.card.style.top = `${position.y}px`;
      resizeCanvas();
      redrawLines();
    } else {
      redrawLines();
      const start = portPoint(canvas, gesture.port.dataset.entity, gesture.port.dataset.property);
      const draft = svgElement('path');
      draft.setAttribute('class', 'connection draft');
      draft.setAttribute('d', gesture.port.dataset.primary === 'true' ? curve(canvasPoint(event), start) : curve(start, canvasPoint(event)));
      svg.append(draft);
    }
  });
  const endGesture = event => {
    if (!gesture) return;
    const current = gesture;
    gesture = null;
    viewport.classList.remove('panning');
    if (viewport.hasPointerCapture(event.pointerId)) viewport.releasePointerCapture(event.pointerId);
    if (current.kind === 'link' && event.type === 'pointerup') {
      const target = document.elementFromPoint(event.clientX, event.clientY)?.closest('.port');
      const connectsKeyToForeignKey = () => target && !target.disabled && target.dataset.primary !== current.port.dataset.primary;
      if (connectsKeyToForeignKey()) {
        const child = current.port.dataset.primary === 'true' ? target : current.port;
        const parent = current.port.dataset.primary === 'true' ? current.port : target;
        callbacks.onConnect(child.dataset.entity, child.dataset.property, parent.dataset.entity);
      }
    } else if (current.kind === 'move' && event.type === 'pointerup') {
      callbacks.onOpen(current.card.dataset.entity);
    }
    redrawLines();
  };
  viewport.addEventListener('pointerup', endGesture);
  viewport.addEventListener('pointercancel', endGesture);
  new ResizeObserver(() => { if (plan) { resizeCanvas(); redrawLines(); } }).observe(viewport);
  return {
    render(nextPlan, nextOptions) {
      plan = nextPlan; options = nextOptions;
      canvas.replaceChildren(svg, ...plan.entities.map(entity => createEntityCard({
        plan, entity, active: options.active === entity.id, onSelect: callbacks.onSelect, onOpen: callbacks.onOpen })));
      resizeCanvas(); redrawLines(); updateCardCounts(canvas, plan);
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

