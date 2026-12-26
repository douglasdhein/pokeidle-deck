// Invoked once per sample from the focused, visible game view. No handlers or page changes.
(() => {
    if (window !== window.top || document.visibilityState !== 'visible') return [];

    const blocked = 'form, input, textarea, select, [contenteditable], [hidden], [aria-hidden="true"], ' +
        'script, style, template, iframe, [role="log"], [id*="chat" i], [class*="chat" i], ' +
        '[id*="login" i], [class*="login" i], [id*="auth" i], [class*="auth-" i]';
    const shown = el => el && !el.closest(blocked) &&
        el.checkVisibility({ checkOpacity: true, checkVisibilityCSS: true }) &&
        el.getBoundingClientRect().width > 0 && el.getBoundingClientRect().height > 0;
    const normal = s => s.normalize('NFD').replace(/\p{M}/gu, '').trim().toLowerCase().replace(/\s+/g, ' ');

    // Only accept the game's map / analyser panels. The fixed area-search placeholder
    // identifies the map toolbar without reading anything typed into it.
    const roots = new Set();
    const mapPanel = '#mapModal, #worldMap, #world-map, #mapPanel, .map-modal, .map-panel, .world-map, ' +
        '.wm-modal, .map-window, [class*="world-map-" i], [class*="map-dialog" i], [class*="mapModal" i], ' +
        '[class*="hunt-analy" i], [id*="huntanaly" i], [class*="huntanaly" i]';
    for (const node of document.querySelectorAll(mapPanel)) {
        if (shown(node)) roots.add(node);
    }
    const mapSearch = 'input[placeholder^="buscar área" i], input[placeholder^="search area" i]';
    for (const field of document.querySelectorAll(mapSearch)) {
        if (!field.checkVisibility({checkOpacity:true, checkVisibilityCSS:true})) continue;
        const panel = field.closest('dialog, [role="dialog"], #modal, .modal, .modal-content, .modal-body, .modal-box, .window-content, .panel-body, .popup-body');
        if (shown(panel)) roots.add(panel);
        const container = field.closest('[class*="map" i],[id*="map" i]');
        if (container) {
            let parent = container;
            for (let i = 0; i < 6 && parent && parent !== document.body; i++, parent = parent.parentElement) {
                if (parent.matches('[class*="map" i],[id*="map" i]') && shown(parent)) roots.add(parent);
            }
        }
    }

    // Only inspect rendered text in a positively identified hunt panel. Clip to
    // scroll containers so off-screen list entries never enter a result.
    function visibleText(node, root) {
        const el = node.parentElement;
        if (!shown(el)) return false;
        const range = document.createRange();
        range.selectNodeContents(node);
        const box = range.getBoundingClientRect();
        const x = (box.left + box.right) / 2, y = (box.top + box.bottom) / 2;
        if (!box.width || !box.height || x < 0 || y < 0 || x >= innerWidth || y >= innerHeight) return false;
        for (let p = el; p; p = p.parentElement) {
            if (p.scrollHeight > p.clientHeight || p.scrollWidth > p.clientWidth) {
                const style = getComputedStyle(p), bounds = p.getBoundingClientRect();
                if (style.overflowY !== 'visible' && (y < bounds.top || y > bounds.bottom)) return false;
                if (style.overflowX !== 'visible' && (x < bounds.left || x > bounds.right)) return false;
            }
            if (p === root) break;
        }
        return true;
    }

    // Match only the exact native labels, scoped to the identified map.
    function find(panel, label) {
        const expression = './/text()[translate(normalize-space(.),"abcdefghijklmnopqrstuvwxyzéÉíÍ",' +
            '"ABCDEFGHIJKLMNOPQRSTUVWXYZEEII")="' + label + '"]';
        const found = document.evaluate(expression, panel, null, XPathResult.ORDERED_NODE_SNAPSHOT_TYPE, null);
        for (let i = 0; i < Math.min(found.snapshotLength, 12); ++i) {
            const node = found.snapshotItem(i);
            if (visibleText(node, panel)) return node.parentElement;
        }
        return null;
    }
    function tokens(scope, root, limit) {
        const parts = [];
        const walker = document.createTreeWalker(scope, NodeFilter.SHOW_TEXT);
        let current, n = 0;
        while ((current = walker.nextNode()) && ++n < 1500 && parts.length < limit) {
            if (!visibleText(current, root) || current.length > 150) continue;
            const part = current.data.trim().replace(/\s+/g, ' ');
            if (part) parts.push(part);
        }
        return parts;
    }
    const nameLevel = /^([\p{L}][\p{L}\p{M}\d .'\u2019:♀♂()!-]{0,63}?)\s+(?:nv|lv|lvl|level|nivel|nível)\.?\s*([0-9][0-9.,]{0,10})$/iu;
    function target(parts) {
        for (let i = 1; i <= Math.min(parts.length, 4); ++i) {
            const match = parts.slice(0, i).join(' ').match(nameLevel);
            if (!match) continue;
            const level = Number(match[2].replace(/[.,]/g, ''));
            if (level > 0 && level <= 10000000) return { Hunt: match[1].trim(), Level: level };
        }
        return null;
    }
    function region(root) {
        const regions = /^(Kanto|Outland|Johto|Hoenn|Sinnoh|Unova|Kalos|Alola|Galar|Paldea)\b/i;
        for (const node of root.querySelectorAll('[aria-selected="true"], [aria-pressed="true"], .active, .selected, .is-active')) {
            if (!shown(node)) continue;
            const name = tokens(node, root, 1)[0]?.match(regions);
            if (name) return name[1];
        }
        const footer = document.evaluate('.//text()[contains(.,"áreas em ") or contains(.,"areas in ")]',
            root, null, XPathResult.ORDERED_NODE_SNAPSHOT_TYPE, null);
        for (let i = 0; i < Math.min(footer.snapshotLength, 4); ++i) {
            const node = footer.snapshotItem(i);
            if (!visibleText(node, root) || node.length > 200) continue;
            const name = node.data.split(/(?:áreas em |areas in )/i)[1]?.trim().match(regions);
            if (name) return name[1];
        }
        return '';
    }
    function rate(parts, label) {
        for (let i = 0; i < parts.length; i++) {
            const line = normal(parts[i]);
            const match = label.exec(line);
            if (!match) continue;
            const value = line.slice(match[0].length).trim() || parts[i + 1] || '';
            if (/^[≈~+]?\s*[\d][\d.,\s]*(?:k|mil|m|mi|b|bi|t|tri)?$/i.test(value)) return value;
        }
        return null;
    }

    let best = [];
    for (const panel of roots) {
        const title = find(panel, 'HUNT ANALYSER') || find(panel, 'HUNT ANALYZER');
        if (!title && !panel.querySelector(mapSearch)?.checkVisibility({checkOpacity:true, checkVisibilityCSS:true})) continue;
        const map = region(panel);
        const rows = [];
        const heading = find(panel, 'POKEMON');
        if (heading) {
            // The filters repeat the level and type labels before the table. Resolve
            // them only inside the same header as the Pokémon column.
            let list = heading.parentElement;
            let confirmed = false;
            while (list && list !== panel && (!title || !list.contains(title)) && !rows.length) {
                if (!confirmed) {
                    const level = find(list, 'NIVEL') || find(list, 'LEVEL') || find(list, 'NIVEL ▲') || find(list, 'NIVEL ▼');
                    confirmed = level && (find(list, 'TIPO') || find(list, 'TYPE'));
                    if (!confirmed) { list = list.parentElement; continue; }
                }
                const levels = document.evaluate('.//text()[starts-with(normalize-space(.),"Nv") or starts-with(normalize-space(.),"Lv")]',
                    list, null, XPathResult.ORDERED_NODE_SNAPSHOT_TYPE, null);
                for (let i = 0; i < Math.min(levels.snapshotLength, 1500) && rows.length < 96; i++) {
                    const node = levels.snapshotItem(i);
                    if (!visibleText(node, panel)) continue;
                    for (let item = node.parentElement, depth = 0; item && item !== list && depth < 5; item = item.parentElement, ++depth) {
                        const hit = target(tokens(item, panel, 5));
                        if (hit) { rows.push({ ...hit, Map: map }); break; }
                    }
                }
                list = list.parentElement;
            }
        }
        for (let detail = title?.parentElement, depth = 0; detail && panel.contains(detail) && depth < 6; detail = detail.parentElement, depth++) {
            if (detail === panel && heading) break;
            const parts = tokens(detail, panel, 28);
            const start = parts.findIndex(p => /^hunt analy[sz]er$/i.test(p));
            if (start >= 0) {
                const hit = target(parts.slice(start + 1));
                const xp = rate(parts, /^(?:xp pokemon|pokemon xp)\s*\/\s*(?:hora|hour|h)\s*:?\s*/);
                const gold = rate(parts, /^(?:ouro|gold|coins?)\s*\/\s*(?:hora|hour|h)\s*:?\s*/);
                if (hit && xp && gold) {
                    rows.push({ ...hit, Map: map, XP: xp, Gold: gold });
                    break;
                }
            }
            if (detail === panel) break;
        }
        if (rows.length > best.length || (rows.length === best.length && map)) best = rows;
    }
    return best;
})()
