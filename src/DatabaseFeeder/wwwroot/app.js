(() => {
  'use strict';

  const $ = id => document.getElementById(id);
  const api = 'api/feeder';
  const state = { entities: [], relationships: [], tables: new Map(), active: null, run: null, busy: false };
  const number = value => new Intl.NumberFormat().format(value);
  const element = (tag, text, className) => {
    const node = document.createElement(tag);
    if (text !== undefined) node.textContent = text;
    if (className) node.className = className;
    return node;
  };
  const option = (text, value) => { const node = element('option', text); node.value = value; return node; };
  const findEntity = id => state.entities.find(entity => entity.id === id);
  const selected = () => [...state.tables.entries()].filter(([, table]) => table.selected);

  async function request(path, options) {
    const response = await fetch(`${api}/${path}`, options);
    const content = await response.text();
    let data;
    try { data = content ? JSON.parse(content) : null; }
    catch { throw new Error(`The server returned an unexpected response (${response.status}).`); }
    if (!response.ok) throw new Error(data?.error || data?.detail || `Request failed (${response.status}).`);
    return data;
  }

  function showError(message) {
    $('error').textContent = message || '';
    $('error').hidden = !message;
  }

  function effectiveCount(id, visited = new Set()) {
    if (visited.has(id)) return null;
    visited.add(id);
    const config = state.tables.get(id);
    if (!config || !config.selected) return null;
    if (!config.parent.entity) return Number(config.rowCount);
    const parentCount = effectiveCount(config.parent.entity, visited);
    return parentCount === null ? null : parentCount * Number(config.parent.childrenPerParent);
  }

  function updateSummary() {
    const tables = selected();
    $('selected-count').textContent = `${tables.length} selected`;
    const counts = tables.map(([id]) => effectiveCount(id));
    const total = counts.reduce((sum, count) => sum + (count || 0), 0);
    $('run-summary').textContent = tables.length
      ? `${number(total)} rows · ${tables.length} ${tables.length === 1 ? 'table' : 'tables'}${counts.includes(null) ? ' · Check parent selections' : ''}`
      : 'Select tables to generate data.';
    $('start').disabled = state.busy || !tables.length || !$('database').value || counts.includes(null);
  }

  function renderTables() {
    $('tables').replaceChildren();
    if (!state.entities.length) $('tables').append(element('p', 'No supported tables were found in the EF model.', 'empty'));
    for (const entity of state.entities) {
      const config = state.tables.get(entity.id);
      const item = element('div', undefined, `table-item${state.active === entity.id ? ' active' : ''}`);
      const checkbox = element('input');
      checkbox.type = 'checkbox'; checkbox.checked = config.selected; checkbox.disabled = state.busy;
      checkbox.setAttribute('aria-label', `Include ${entity.schema}.${entity.table}`);
      checkbox.addEventListener('change', () => {
        config.selected = checkbox.checked;
        if (checkbox.checked) state.active = entity.id;
        renderTables(); renderConfiguration(); updateSummary();
      });
      const button = element('button', undefined, 'table-select');
      button.type = 'button'; button.setAttribute('aria-pressed', String(state.active === entity.id));
      button.append(element('span', entity.table, 'table-name'), element('span', entity.schema, 'table-schema'));
      button.addEventListener('click', () => { state.active = entity.id; renderTables(); renderConfiguration(); });
      item.append(checkbox, button); $('tables').append(item);
    }
  }

  function field(label, control, help) {
    const wrapper = element('div', undefined, 'field');
    const labelElement = element('label', label); labelElement.htmlFor = control.id;
    wrapper.append(labelElement, control);
    if (help) wrapper.append(element('small', help));
    return wrapper;
  }

  function renderConfiguration() {
    const entity = findEntity(state.active);
    if (!entity) return;
    const config = state.tables.get(entity.id);
    $('configuration-heading').textContent = entity.name;
    $('table-path').textContent = `${entity.schema}.${entity.table}`;
    $('configuration').replaceChildren();
    const rowsSection = element('div', undefined, 'config-section');
    const fields = element('div', undefined, 'fields-row');
    const count = element('input'); count.type = 'number'; count.id = 'row-count'; count.min = '1'; count.step = '1'; count.value = config.rowCount;
    count.disabled = state.busy || !!config.parent.entity;
    count.addEventListener('input', () => { config.rowCount = count.value; updateSummary(); });
    fields.append(field('Row count', count, config.parent.entity ? 'Calculated from parent rows × children per parent.' : undefined));
    const parent = element('select'); parent.id = 'parent-entity'; parent.disabled = state.busy;
    parent.append(option('Independent rows', ''));
    for (const other of state.entities.filter(other => other.id !== entity.id)) {
      const suggested = state.relationships.some(relation => relation.entity === entity.id && relation.parentEntity === other.id);
      parent.append(option(`${other.schema}.${other.table}${suggested ? ' · suggested' : ''}`, other.id));
    }
    parent.value = config.parent.entity;
    parent.addEventListener('change', () => {
      config.parent.entity = parent.value;
      const suggested = state.relationships.find(relation => relation.entity === entity.id && relation.parentEntity === parent.value);
      config.parent.foreignKey = suggested?.foreignKey || '';
      renderConfiguration(); updateSummary();
    });
    fields.append(field('Parent table', parent)); rowsSection.append(fields);
    if (config.parent.entity) {
      count.value = effectiveCount(entity.id) ?? 0;
      const relations = element('div', undefined, 'fields-row relationship-fields');
      const foreignKey = element('select'); foreignKey.id = 'foreign-key'; foreignKey.disabled = state.busy;
      foreignKey.append(option('Select a foreign key', ''));
      for (const property of entity.properties.filter(property => !property.generated && !property.primaryKey && /^Guid$/i.test(property.type))) foreignKey.append(option(property.name, property.name));
      foreignKey.value = config.parent.foreignKey;
      foreignKey.addEventListener('change', () => { config.parent.foreignKey = foreignKey.value; renderConfiguration(); });
      const children = element('input'); children.id = 'children-count'; children.type = 'number'; children.min = '1'; children.step = '1'; children.value = config.parent.childrenPerParent; children.disabled = state.busy;
      children.addEventListener('input', () => { config.parent.childrenPerParent = children.value; count.value = effectiveCount(entity.id) ?? 0; updateSummary(); });
      relations.append(field('Child foreign-key property', foreignKey), field('Children per parent', children)); rowsSection.append(relations);
      if (!state.tables.get(config.parent.entity)?.selected) rowsSection.append(element('p', 'Include the parent table in this run to generate related rows.', 'error-text'));
    }
    $('configuration').append(rowsSection);
    const values = element('div', undefined, 'config-section');
    values.append(element('h3', 'Column values'));
    const headings = element('div', undefined, 'column-grid column-heading');
    headings.append(element('span', 'PROPERTY / TYPE'), element('span', 'SOURCE'), element('span', 'VALUE')); values.append(headings);
    for (const [index, property] of entity.properties.entries()) {
      const row = element('div', undefined, 'column-grid');
      const name = element('div', property.name, 'property-name');
      name.append(element('span', `${property.column !== property.name ? property.column + ' · ' : ''}${property.type}${property.nullable ? ' · nullable' : ''}`, 'property-type')); row.append(name);
      if (property.generated || property.primaryKey || (config.parent.entity && property.name === config.parent.foreignKey)) {
        row.append(element('span', property.generated ? 'Database generated' : property.primaryKey ? 'Generated key' : 'From parent key', 'generated-label'));
      } else {
        const source = element('select'); source.id = `source-${index}`; source.disabled = state.busy;
        source.setAttribute('aria-label', `${property.name} value source`);
        source.append(option('Random', 'random'), option('Fixed', 'fixed'));
        if (property.nullable) source.append(option('Null', 'null'));
        const valueConfig = config.values[property.name] || { mode: 'random', value: '' };
        source.value = valueConfig.mode;
        source.addEventListener('change', () => { config.values[property.name] = { mode: source.value, value: valueConfig.value }; renderConfiguration(); });
        row.append(source);
        if (valueConfig.mode === 'fixed') {
          const boolean = /^(Boolean|bool)$/i.test(property.type);
          let input;
          if (property.enumValues?.length || boolean) {
            input = element('select'); input.append(option('Select value', ''));
            for (const value of (boolean ? ['true', 'false'] : property.enumValues)) input.append(option(value, value));
          } else {
            input = element('input'); input.type = 'text';
          }
          input.id = `value-${index}`; input.className = 'column-value'; input.value = valueConfig.value; input.disabled = state.busy;
          input.setAttribute('aria-label', `${property.name} fixed value`);
          input.addEventListener('input', () => { config.values[property.name] = { mode: 'fixed', value: input.value }; });
          row.append(input);
        } else row.append(element('span', valueConfig.mode === 'null' ? 'NULL' : property.enumValues?.length ? 'Defined enum values' : '—', 'muted'));
      }
      values.append(row);
      if (!property.generated && !property.primaryKey && /^Guid$/i.test(property.type) && !(config.parent.entity && property.name === config.parent.foreignKey)) {
        const settings = config.values[property.name];
        if (!settings || settings.mode === 'random') {
          const note = element('p', `${property.name}: random GUIDs do not reference existing rows. Set a parent mapping or fixed value to link records.`, 'muted');
          values.append(note);
        }
      }
    }
    $('configuration').append(values);
  }

  function fixedValue(property, value) {
    if (/^(Boolean|bool)$/i.test(property.type)) {
      if (!['true', 'false'].includes(value)) throw new Error(`Select a fixed value for ${property.name}.`);
      return value === 'true';
    }
    if (/^(Byte|SByte|Int16|Int32|UInt16|UInt32|Single|Double|Decimal|int|short|byte|float|double|decimal)$/i.test(property.type)) {
      const parsed = Number(value);
      if (!value.trim() || !Number.isFinite(parsed)) throw new Error(`${property.name} requires a numeric fixed value.`);
      return parsed;
    }
    // Keep 64-bit integers as strings to preserve precision through JSON.
    if (property.enumValues?.length && !value) throw new Error(`Select a fixed value for ${property.name}.`);
    return value;
  }

  function buildRequest() {
    const tables = selected().map(([id, config]) => {
      const entity = findEntity(id);
      const count = effectiveCount(id);
      if (!Number.isSafeInteger(count) || count < 1) throw new Error(`Enter a positive whole row count for ${entity.table} and select its parents without circular relationships.`);
      if (config.parent.entity && (!config.parent.foreignKey || !Number.isSafeInteger(Number(config.parent.childrenPerParent)) || Number(config.parent.childrenPerParent) < 1)) throw new Error(`Select a foreign key and positive whole children count for ${entity.table}.`);
      const values = {};
      for (const property of entity.properties) {
        if (property.generated || property.primaryKey || (config.parent.entity && property.name === config.parent.foreignKey)) continue;
        const settings = config.values[property.name];
        if (settings?.mode === 'fixed') values[property.name] = fixedValue(property, settings.value);
        if (settings?.mode === 'null') values[property.name] = null;
      }
      return { entity: id, rowCount: config.parent.entity ? count : Number(config.rowCount), values, parent: config.parent.entity ? { ...config.parent, childrenPerParent: Number(config.parent.childrenPerParent) } : null };
    });
    return { database: $('database').value, tables };
  }

  function setBusy(busy) {
    state.busy = busy;
    $('database').disabled = busy || !$('database').options.length;
    $('refresh').disabled = busy;
    $('cancel').hidden = !busy;
    $('cancel').disabled = false;
    renderTables(); renderConfiguration(); updateSummary();
  }

  function renderRun(run) {
    const status = run.status.toLowerCase();
    $('progress-area').hidden = false;
    $('run-status').textContent = status[0].toUpperCase() + status.slice(1);
    $('run-status').className = `badge ${status === 'completed' ? 'success' : status === 'failed' ? 'error' : ['running', 'queued'].includes(status) ? 'running' : ''}`;
    $('progress-label').textContent = `${number(run.rowsInserted)} / ${number(run.totalRows)} rows inserted`;
    $('progress').value = run.totalRows ? Math.min(100, run.rowsInserted / run.totalRows * 100) : 0;
    $('run-error').textContent = run.error || '';
    $('run-error').hidden = !run.error;
    return ['completed', 'cancelled', 'failed'].includes(status);
  }

  async function pollRun() {
    if (!state.run) return;
    try {
      const run = await request(`runs/${encodeURIComponent(state.run)}`);
      showError('');
      if (renderRun(run)) { setBusy(false); state.run = null; return; }
    } catch (error) {
      showError(`${error.message} Progress connection lost; retrying. The run may still be active.`);
    }
    window.setTimeout(pollRun, 1000);
  }

  async function loadDatabases() {
    $('refresh').disabled = true; $('database').disabled = true;
    const previous = $('database').value;
    try {
      const databases = await request('databases');
      $('database').replaceChildren(option('Select a database', ''));
      for (const database of databases) $('database').append(option(database, database));
      if (databases.includes(previous)) $('database').value = previous;
      if (!databases.length) showError('No accessible databases were found for the configured SQL connection.');
      $('database').disabled = !databases.length;
    } catch (error) {
      $('database').replaceChildren(option('Connection unavailable', '')); showError(error.message);
    } finally { $('refresh').disabled = false; updateSummary(); }
  }

  $('refresh').addEventListener('click', () => { showError(''); loadDatabases(); });
  $('database').addEventListener('change', updateSummary);
  $('start').addEventListener('click', async () => {
    showError('');
    try {
      const payload = buildRequest(); setBusy(true);
      const run = await request('runs', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) });
      state.run = run.id; renderRun(run); pollRun();
    } catch (error) { showError(error.message); setBusy(false); }
  });
  $('cancel').addEventListener('click', async () => {
    if (!state.run) return;
    $('cancel').disabled = true;
    try { await request(`runs/${encodeURIComponent(state.run)}/cancel`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{}' }); }
    catch (error) { showError(error.message); $('cancel').disabled = false; }
  });

  async function initialize() {
    try {
      const model = await request('model');
      state.entities = model.entities; state.relationships = model.relationships || [];
      for (const entity of state.entities) state.tables.set(entity.id, { selected: false, rowCount: 1000, values: {}, parent: { entity: '', foreignKey: '', childrenPerParent: 3 } });
      $('model-status').textContent = `${state.entities.length} tables available`;
      $('model-status').className = 'badge success'; renderTables();
      await loadDatabases();
    } catch (error) {
      $('model-status').textContent = 'Configuration required'; $('model-status').className = 'badge error';
      $('tables').replaceChildren(element('p', 'Model unavailable', 'empty'));
      $('database').replaceChildren(option('Configuration required', ''));
      showError(error.message);
    }
  }
  initialize();
})();
