/**
 * The relationship graph: cards and lines, panning, moving cards, drawing links and zooming around the view's centre.
 * The viewport scrolls a sizer as big as the zoomed canvas; the canvas keeps unzoomed coordinates and is scaled with CSS.
 * A key and a reference can be dropped on each other either way; the reference always becomes the child.
 */
import { createEntityCard, updateCardCounts } from './entity-card.js';
import { renderConnections, svgElement, rowGeometry, pointGeometry, linkPath } from './graph-connections.js';
import { element } from './controls.js';
import { CardLayout, Zoom } from '../core/constants.js';
import { linkHues } from './link-colors.js';

const MAIN_BUTTON = 0;

const clampZoom = value => Math.min(Zoom.Max, Math.max(Zoom.Min, Math.round(value * 10) / 10));

export function createGraph(viewport, callbacks) {
  const svg = svgElement('svg');
  svg.classList.add('graph-lines');

  const canvas = element('div', undefined, 'graph-canvas');
  canvas.append(svg);

  const sizer = element('div', undefined, 'graph-sizer');
  sizer.append(canvas);
  viewport.replaceChildren(sizer);

  let plan;
  let options;
  let gesture;
  let zoom = Zoom.Default;

  const redrawLines = () => renderConnections(svg, canvas, plan, options.edge, callbacks.onEdge);

  const canvasPoint = event => {
    const rect = canvas.getBoundingClientRect();
    return { x: (event.clientX - rect.left) / zoom, y: (event.clientY - rect.top) / zoom };
  };

  function resizeCanvas() {
    const cards = [...canvas.querySelectorAll('.entity-card')];
    const cardRights = [...plan.tables.values()].map(table => table.position.x + CardLayout.CardWidth);
    const cardBottoms = cards.map(card => card.offsetTop + card.offsetHeight + CardLayout.CanvasPadding);

    const width = Math.max(viewport.clientWidth / zoom, ...cardRights);
    const height = Math.max(viewport.clientHeight / zoom, ...cardBottoms);

    canvas.style.width = `${width}px`;
    canvas.style.height = `${height}px`;
    canvas.style.transform = `scale(${zoom})`;

    sizer.style.width = `${width * zoom}px`;
    sizer.style.height = `${height * zoom}px`;
  }

  function setZoom(value) {
    const next = clampZoom(value);
    if (next === zoom || !plan) return zoom;

    const centerX = (viewport.scrollLeft + viewport.clientWidth / 2) / zoom;
    const centerY = (viewport.scrollTop + viewport.clientHeight / 2) / zoom;

    zoom = next;
    resizeCanvas();

    viewport.scrollLeft = centerX * zoom - viewport.clientWidth / 2;
    viewport.scrollTop = centerY * zoom - viewport.clientHeight / 2;

    callbacks.onZoom?.(zoom);
    return zoom;
  }

  function startGesture(event) {
    const row = event.target.closest('.guid-row.linkable');
    const isCardDrag = event.target.closest('[data-drag-handle]') && event.target.type !== 'checkbox';
    const isBackground = [viewport, sizer, canvas, svg].includes(event.target);

    if (row) {
      event.preventDefault();
      return { kind: 'link', row };
    }

    if (isCardDrag) {
      event.preventDefault();
      const card = event.target.closest('.entity-card');
      const position = { ...plan.tables.get(card.dataset.entity).position };
      return { kind: 'move', card, start: canvasPoint(event), position };
    }

    if (isBackground) {
      viewport.classList.add('panning');
      return { kind: 'pan', x: event.clientX, y: event.clientY, left: viewport.scrollLeft, top: viewport.scrollTop };
    }

    return null;
  }

  function pan(event) {
    viewport.scrollLeft = gesture.left - event.clientX + gesture.x;
    viewport.scrollTop = gesture.top - event.clientY + gesture.y;
  }

  function moveCard(event) {
    const current = canvasPoint(event);
    const position = plan.tables.get(gesture.card.dataset.entity).position;

    position.x = Math.max(0, gesture.position.x + current.x - gesture.start.x);
    position.y = Math.max(0, gesture.position.y + current.y - gesture.start.y);

    gesture.card.style.left = `${position.x}px`;
    gesture.card.style.top = `${position.y}px`;

    resizeCanvas();
    redrawLines();
  }

  function drawDraftLink(event) {
    redrawLines();

    const { entity, property } = gesture.row.dataset;
    const from = rowGeometry(canvas, entity, property);

    const draft = svgElement('path');
    draft.setAttribute('class', 'connection draft');
    draft.setAttribute('d', linkPath(from, pointGeometry(canvasPoint(event))));
    svg.append(draft);

    gesture.moved = true;
  }

  function finishLink(event, { row: source, moved }) {
    const target = document.elementFromPoint(event.clientX, event.clientY)?.closest('.guid-row.linkable');

    if (!target || target === source) {
      if (!moved) callbacks.onOpen(source.dataset.entity);
      return;
    }

    if (target.dataset.primary === source.dataset.primary) return;

    const sourceIsKey = source.dataset.primary === 'true';
    const child = sourceIsKey ? target : source;
    const parent = sourceIsKey ? source : target;

    callbacks.onConnect(child.dataset.entity, child.dataset.property, parent.dataset.entity);
  }

  viewport.addEventListener('pointerdown', event => {
    if (event.button !== MAIN_BUTTON || !plan) return;

    gesture = startGesture(event);
    if (gesture) viewport.setPointerCapture(event.pointerId);
  });

  viewport.addEventListener('pointermove', event => {
    if (gesture?.kind === 'pan') pan(event);
    else if (gesture?.kind === 'move') moveCard(event);
    else if (gesture?.kind === 'link') drawDraftLink(event);
  });

  function endGesture(event) {
    if (!gesture) return;

    const current = gesture;
    const completed = event.type === 'pointerup';

    viewport.classList.remove('panning');
    if (viewport.hasPointerCapture(event.pointerId)) viewport.releasePointerCapture(event.pointerId);

    if (current.kind === 'link' && completed) finishLink(event, current);
    else if (current.kind === 'move' && completed) callbacks.onOpen(current.card.dataset.entity);

    gesture = null;
    redrawLines();
  }

  viewport.addEventListener('pointerup', endGesture);
  viewport.addEventListener('pointercancel', endGesture);

  new ResizeObserver(() => {
    if (!plan) return;
    resizeCanvas();
    redrawLines();
  }).observe(viewport);

  return {
    render(nextPlan, nextOptions) {
      plan = nextPlan;
      options = nextOptions;

      const hues = linkHues(plan);
      // the other end of the selected link, from the open table's point of view
      const edge = options.edge;
      const linked = edge && (edge.entity === options.active ? edge.parentEntity : edge.entity);

      const cards = plan.entities.map(entity => createEntityCard({
        plan,
        entity,
        hues,
        active: options.active === entity.id,
        linkedHue: linked === entity.id ? hues.get(edge.parentEntity) : undefined,
        onSelect: callbacks.onSelect,
        onOpen: callbacks.onOpen,
        onCount: callbacks.onCount
      }));

      canvas.replaceChildren(svg, ...cards);

      resizeCanvas();
      redrawLines();
      updateCardCounts(canvas, plan);
    },

    refresh() {
      redrawLines();
      updateCardCounts(canvas, plan);
    },

    zoomBy: step => setZoom(zoom + step),

    resetView() {
      setZoom(Zoom.Default);
      viewport.scrollTo({ left: 0, top: 0, behavior: 'instant' });
    },

    focus(id) {
      const card = [...canvas.querySelectorAll('.entity-card')].find(card => card.dataset.entity === id);
      if (!card) return;

      const left = card.offsetLeft * zoom - (viewport.clientWidth - card.offsetWidth * zoom) / 2;
      const top = card.offsetTop * zoom - (viewport.clientHeight - card.offsetHeight * zoom) / 2;

      viewport.scrollTo({ left: Math.max(0, left), top: Math.max(0, top), behavior: 'smooth' });
    }
  };
}
