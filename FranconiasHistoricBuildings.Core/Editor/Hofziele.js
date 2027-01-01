(function (site, links, saved, standard, german, damaged, visible, door, seats, revision, coreVersion) {
    "use strict";
    var imperial = site === "Kaiserburg", palace = site === "Ehrenburg", castle = site === "Callenberg";
    // EditorTools dockt die IDs der früheren Einzelmods alle 500 ms neu an.
    // Eigene DOM-IDs, die Schnittstelle zu EditorSession bleibt erhalten.
    var prefix = "fhb-court-" + site.toLowerCase(), global = "__" + site.toLowerCase() + "Hof";
    var callName = "FranconiasHistoricBuildings.Core." + site + ".hofziele";
    var spanX = imperial ? 156 : palace ? 202 : castle ? 44.8 : 282, spanY = imperial ? 90 : palace ? 112 : castle ? 32 : 155.1, ratio = spanY / spanX;
    var activeId = 0, pending = null, routes;
    var list = window.__fhbCourtList || {rows:[], folded:false, page:0, active:null};
    if (window[global]) window[global].dispose();
    var row = {layout:layoutRow, dirty:false}, pageSize = 5, foldBtn, prevPage, nextPage;
    var root, menu, panel, board, map, layer, message, summary, title, undoBtn, clearBtn, saveBtn, deleteBtn, resetBtn, visibleBtn, launcher;
    var doorPin, normal = 50, museumWeight, museum = -2, focusLabel, weightLabel, valueLabel, shareLabel, museumBtn, equalBtn;
    var steps = [], changes = [0,-10,-1,null,1,10,100], total = 0;
    var banks = seats || [], bankWeights, pins = [], bankLayer, bankBtn, prevBank, nextBank, showBanks = true, regularTotal = 0;
    var undo = [], draft = parse(saved), selected = -1, drag = null, opened = false, writing = false, disposed = false;
    // Bei Veste und Callenberg enthält das Kartenbild bereits Wege und Eingangsraute.
    var scale = 1, W = 0, H = 0, samples = [], marks = [], drawRoutes = palace || imperial;
    var navy = "#122832", light = "#e7f2f5", muted = "#afc8cf", aqua = "#61e1d3", amber = "#ffba55";
    function tr(de, en) { return german ? de : en; }
    function parse(s) {
        var split = s.split("~"), parts = split[0].split("|");
        bankWeights = {};
        if (split[1]) split[1].split(",").forEach(function (row) {
            var n = row.lastIndexOf(":");
            bankWeights[row.slice(0,n)] = +row.slice(n+1);
        });
        museumWeight = parts.length === 2 ? +parts[1] : normal;
        return parts[0].split(",").map(function (row) {
            var a = row.split(":");
            return [+a[0], +a[1], a.length === 3 ? +a[2] : normal];
        });
    }
    function encode() {
        var extra = Object.keys(bankWeights).filter(function(k){ return bankWeights[k] !== normal; }).sort().map(function (k) { return k + ":" + bankWeights[k]; });
        return draft.map(function (p) {
            return p[0] + ":" + p[1] + (p[2] === normal ? "" : ":" + p[2]);
        }).join(",") + (museumWeight === normal ? "" : "|" + museumWeight) +
            (extra.length ? "~" + extra.join(",") : "");
    }
    function node(tag, parent, id, label) {
        var n = document.createElement(tag), st = n.style;
        n.id = prefix + "-" + id;
        st.position = "absolute";
        st.boxSizing = "border-box";
        st.display = "flex";
        st.flexDirection = "row";
        st.alignItems = "center";
        st.justifyContent = "flex-start";
        st.color = light;
        st.whiteSpace = "nowrap";
        st.fontWeight = "500";
        st.userSelect = "none";
        if (label) n.textContent = label;
        parent.appendChild(n);
        return n;
    }
    function px(x) { return Math.round(x) + "px"; }
    function box(n, x, y, w, h, font) {
        var st = n.style;
        st.left = px(x); st.top = px(y); st.width = px(w); st.height = px(h);
        if (font) st.fontSize = px(font);
    }
    function halt(e) { e.preventDefault(); e.stopPropagation(); }
    function action(parent, id, label, fn, primary) {
        var n = node("div", parent, id, label), st = n.style;
        st.borderRadius = "6px"; st.justifyContent = "center"; st.cursor = "pointer";
        st.fontWeight = "600"; st.pointerEvents = "auto";
        st.backgroundColor = primary ? aqua : "#284752";
        st.color = primary ? navy : light;
        n.addEventListener("mouseenter", function () { if (!n.locked) st.backgroundColor = primary ? "#97f7e9" : "#40616c"; });
        n.addEventListener("mouseleave", function () { st.backgroundColor = primary ? aqua : "#284752"; });
        n.addEventListener("mousedown", function (e) {
            halt(e);
            if (e.button === 0 && !n.locked && !drag && !writing) fn();
        });
        return n;
    }
    function lock(n, disabled) {
        n.locked = disabled;
        n.style.opacity = disabled ? "0.42" : "1";
        n.style.cursor = disabled ? "default" : "pointer";
    }
    function pos(p) {
        var c = links[p[0]], t = p[1] / 1000, s = 1 - t, a = s*s*s, b = 3*t*s*s, h = 3*t*t*s, d = t*t*t;
        return [c[0]*a + c[2]*b + c[4]*h + c[6]*d, c[1]*a + c[3]*b + c[5]*h + c[7]*d];
    }
    function dist(a, b) { var x = a[0]-b[0], y = a[1]-b[1]; return x*x + y*y; }
    function palaceZones() {
        return german ? ["Platz","Denkmal","Ehrenhof","Alter Hof"] : ["Square","Monument","Forecourt","Old court"];
    }
    function imperialZones() {
        return german ? ["Vorhof","Brunnen","Sinwellturm","Burghof"] : ["Forecourt","Well","Sinwell Tower","Inner court"];
    }
    function area(p) {
        var i = p[0];
        if (imperial) return i < 11 ? 0 : i < 19 ? 1 : i < 29 ? 2 : 3;
        if (palace) return i <= 8 || i >= 42 ? 0 : i <= 20 ? 1 : i <= 35 ? 2 : 3;
        if (castle) return i === 4 ? 3 : i <= 13 ? 0 : i <= 15 ? 1 : 2;
        return i >= 78 ? 3 : i >= 56 && i <= 62 ? 2 : i >= 24 && i <= 47 ? 0 : 1;
    }
    function prepare() {
        for (var i = 0; i < links.length; i++) if (links[i] && links[i][9] > 0) {
            for (var k = links[i][8]; k <= links[i][9]; k += 5) {
                var p = [i, k];
                samples.push([p, pos(p)]);
            }
        }
    }
    function pointer(e) {
        var r = board.getBoundingClientRect();
        return [((e.clientX-r.left)/r.width-.5)*spanX, ((e.clientY-r.top)/r.height-.5)*spanY];
    }
    function nearest(pt) {
        var best = Math.pow((castle ? Math.max(.76,630/W) : Math.max(2.5,4000/W)), 2), found = null;
        for (var i = 0; i < samples.length; i++) {
            var gap = dist(pt, samples[i][1]);
            if (gap < best) { found = samples[i][0]; best = gap; }
        }
        return found;
    }
    function hit(pt) {
        var gap = Math.pow((castle ? Math.max(.44,500/W) : Math.max(1.7,2680/W)), 2), index = -1;
        for (var i = 0; i < draft.length; i++) {
            var d = dist(pt, pos(draft[i]));
            if (d < gap) { gap = d; index = i; }
        }
        return index;
    }
    function free(p, skip) {
        var a = pos(p);
        for (var i = 0; i < draft.length; i++)
            if (i !== skip && dist(a, pos(draft[i])) < 2.31) return false;
        return true;
    }
    function remember(value) {
        if (value === encode()) return;
        undo.push(value);
        if (undo.length > 50) undo.shift();
    }
    function say(msg, color) {
        message.textContent = msg;
        message.style.color = color || muted;
    }
    function help() {
        if (damaged) return say(tr("Eigene Datei unlesbar oder anderer Hofplan. Beim Speichern wird die alte Datei gesichert.",
            "Invalid settings or different layout. Saving keeps a copy of the old file."), amber);
        if (!regularTotal) return say(tr("Mindestens ein Punkt oder das Museum braucht Gewicht für Gäste, die keine Bank nutzen.",
            "Keep a stop or the museum active for visitors who cannot use benches."), amber);
        if (geometry(encode()) !== geometry(saved)) return say(tr(
            "„Ziele übernehmen“ ändert die Zielmarker. Danach das Gebäude im Editor speichern.",
            "“Apply stops” changes the building’s markers. Then save the building in the editor."), amber);
        if (selected < museum) {
            var side = pins[-3-selected].edge;
            return say(side ? tr("Bank außerhalb des Bilds. Das Symbol am Rand zeigt die Richtung. 3D zeigt die genaue Lage.",
                "Bench outside the map. The edge symbol shows its direction. Use 3D for the exact position.") :
                tr("0 schließt die Bank aus. 50 ist Standard. 100 zählt doppelt. Der Anteil gilt bei voller Auswahl.",
                "0 skips this bench. 50 is standard. 100 counts twice. Shares assume all stops are available."));
        }
        if ((selected === museum || selected >= 0) && !(castle && selected >= 0 && area(draft[selected]) === 3)) return say(tr("50 ist Standard. 100 zählt doppelt. 0 schließt das Ziel aus. Anteil bei voller Auswahl.",
            "50 is standard. 100 counts twice, 0 skips the stop. Shares assume all stops are available."));
        if (castle && selected >= 0 && area(draft[selected]) === 3)
            return say(tr("Unterhof · Dieses Ziel liegt vor der Treppe.", "Lower yard · This stop is before the stairs."), amber);
        say(tr("Punkt anklicken oder ziehen   ·   Klick auf Weg fügt hinzu   ·   Rechtsklick löscht",
               "Click or drag a stop   ·   Click a path to add a stop   ·   Right-click to remove"));
    }
    function weight() {
        if (selected < museum) return bankWeight(-3-selected);
        return selected === museum ? museumWeight : selected >= 0 ? draft[selected][2] : 0;
    }
    function adjust(step) {
        if (selected === -1) return;
        var before = encode(), value = step === 0 || step === 100 ? step : Math.min(100, Math.max(0, weight()+step));
        if (selected < museum) {
            var key = banks[-3-selected][0];
            if (value === normal) delete bankWeights[key];
            else bankWeights[key] = value;
        } else if (selected === museum) museumWeight = value;
        else draft[selected][2] = value;
        remember(before); draw(); help();
    }
    function bankWeight(i) {
        var value = bankWeights[banks[i][0]];
        return value === undefined ? normal : value;
    }
    function updateBenches(list, version) {
        if (version <= revision) return;
        var id = selected < museum ? banks[-3-selected][3] : 0, old = {}, next = {};
        banks.forEach(function (b) { old[b[3]] = bankWeights[b[0]]; });
        if (id) selected = -1;
        list.forEach(function (b,i) {
            if (old[b[3]] !== undefined) next[b[0]] = old[b[3]];
            if (id === b[3]) selected = -3-i;
        });
        // Ein alter Undo-Eintrag darf keine entfernte oder versetzte Bank wieder aktivieren.
        if (banks.length !== list.length || banks.some(function (b,i) {
            return b[0] !== list[i][0] || b[3] !== list[i][3];
        })) undo = [];
        bankWeights = next;
        banks = list;
        revision = version;
        draw();
        if (!drag) help();
    }
    function chooseBank(i) {
        if (!banks.length) return;
        showBanks = true;
        selected = -3-((i+banks.length)%banks.length);
        draw(); help();
    }
    function makePin(i) {
        var pin = node("div", bankLayer, "bench-" + i), st = pin.style;
        st.borderRadius = "5px"; st.border = "2px solid #ffffff";
        st.boxShadow = "0 1px 3px #152139";
        st.cursor = "pointer"; st.pointerEvents = "auto";
        pin.addEventListener("mousedown",function(e){
            halt(e);
            if (e.button === 0 && !writing && !drag) chooseBank(i);
        });
        function bar(j,x,y,w,h) {
            var part = node("div",pin,"bench-" + i + "-" + j).style;
            part.pointerEvents="none"; part.backgroundColor="#ffffff";
            part.left=x+"%"; part.top=y+"%"; part.width=w+"%"; part.height=h+"%";
        }
        bar(0,20,19,60,24); bar(1,12,49,76,13); bar(2,20,60,10,22); bar(3,70,60,10,22);
        return pin;
    }
    function drawBanks() {
        var n = banks.length, index = -3-selected, active = index >= 0;
        var id = active ? banks[index][3] : 0;
        if (id !== activeId) {
            activeId = id;
            window.engine.call(callName, "pick:" + id);
        }
        bankBtn.textContent = active ? tr("Bank ","Bench ") + (index+1) + "/" + n :
            tr("Bänke ","Benches ") + n;
        bankBtn.style.color = showBanks ? "#e1caff" : muted;
        lock(prevBank,!n); lock(nextBank,!n); lock(bankBtn,!n);
        bankLayer.style.display = showBanks ? "flex" : "none";
        while (pins.length > n) bankLayer.removeChild(pins.pop());
        for (var i = 0; i < n; i++) {
            if (!pins[i]) pins.push(makePin(i));
            var pin = pins[i], b = banks[i], on = index === i, disabled = bankWeight(i) === 0;
            var size = Math.max(17,Math.round((on ? 32 : 24)*scale)), pad = size/2+3;
            var x = W*(.5+b[1]/spanX), y = H*(.5+b[2]/spanY);
            pin.edge = x < 0 || x > W || y < 0 || y > H;
            box(pin,Math.max(pad,Math.min(W-pad,x))-size/2,Math.max(pad,Math.min(H-pad,y))-size/2,size,size);
            pin.style.backgroundColor = disabled ? "#626b75" : "#6e37a5";
            pin.style.border = on ? "3px solid #ffc859" : "2px solid #ffffff";
            pin.style.zIndex = on ? "3" : "1";
        }
    }
    function makeControls() {
        focusLabel = node("div",frame,"focus");
        weightLabel = node("div",frame,"weight-label");
        changes.forEach(function (step, i) {
            if (step === null) {
                valueLabel = node("div",frame,"weight");
                valueLabel.style.justifyContent = "center";
                valueLabel.style.fontWeight = "700";
                valueLabel.style.backgroundColor = "#0a1921";
                valueLabel.style.borderRadius = "6px";
                steps[i] = valueLabel;
            } else {
                var sign = step > 0 && step < 100 ? "+" : "";
                steps[i] = action(frame,"step-" + step, sign + step, function () { adjust(step); });
            }
        });
        shareLabel = node("div",frame,"share");
        shareLabel.style.justifyContent = "center";
        shareLabel.style.fontWeight = "600";
        museumBtn = action(frame,"museum","",function () {
            selected = selected === museum ? -1 : museum; draw(); help();
        });
        equalBtn = action(frame,"equal","",function () {
            var old = encode();
            museumWeight = normal;
            bankWeights = {};
            draft.forEach(function (p) { p[2] = normal; });
            remember(old); draw(); help();
        });
    }
    function drawControls() {
        var chosen = selected !== -1, w = weight(), changed = museumWeight !== normal;
        if (door && (drawRoutes || selected === museum || museumWeight === 0)) {
            var size = Math.max(12, Math.round(W*(drawRoutes ? .0125 : castle ? .026 : .016)));
            box(doorPin, W*(.5+door[0]/spanX)-size/2, H*(.5+door[1]/spanY)-size/2, size, size);
            doorPin.style.display = "flex";
            if (drawRoutes) {
                doorPin.style.transform = "rotate(45deg)";
                doorPin.style.borderRadius = "0px";
                doorPin.style.border = px(Math.max(2,size*.17)) + " solid #102f3a";
                doorPin.style.boxShadow = "none";
            }
            doorPin.style.backgroundColor = selected === museum ? "#ad245f" : museumWeight === 0 ? "#65747b" : "#ffffff";
        } else doorPin.style.display = "none";
        total = museumWeight;
        for (var i = 0; i < draft.length; i++) {
            total += draft[i][2];
            changed = changed || draft[i][2] !== normal;
        }
        regularTotal = total;
        for (var b = 0; b < banks.length; b++) total += bankWeight(b);
        changed = changed || Object.keys(bankWeights).length > 0;
        var percent = total ? w*100/total : 0;
        var text = percent > 0 && percent < .01 ? "<0.01" : percent.toFixed(2).replace(/\.00$/, "");
        focusLabel.textContent = selected < museum ? tr("Bank ","Bench ") + (-2-selected) :
            selected === museum ? "Museum" :
            chosen ? tr("Punkt ","Stop ") + (selected+1) : tr("Punkt wählen","Pick a stop");
        focusLabel.style.color = chosen ? light : muted;
        weightLabel.textContent = tr("Gewicht","Weight");
        weightLabel.style.color = muted;
        valueLabel.textContent = chosen ? String(w) : "–";
        shareLabel.textContent = tr("Anteil ","Share ") + (chosen && total ? (german ? text.replace(".", ",") : text) + " %" : "–");
        valueLabel.style.color = shareLabel.style.color = !chosen ? muted : w === 0 ? amber : aqua;
        museumBtn.textContent = "Museum";
        museumBtn.style.color = selected === museum ? aqua : museumWeight === 0 ? amber : light;
        equalBtn.textContent = tr("Alle auf 50","All to 50");
        lock(equalBtn, !changed);
        changes.forEach(function (step,i) {
            if (step !== null) lock(steps[i], !chosen || (step <= 0 ? w === 0 : w === 100));
        });
    }
    function sizeControls(s) {
        var u = Math.min(s,(W-40*s)/830), y = H+78*s, x = 22*s;
        function place(n, width, font) {
            box(n,x,y,width*u,36*s,font*u);
            x += (width+5)*u;
        }
        place(focusLabel,106,15);
        place(weightLabel,68,15);
        var sizes = [38,42,38,53,38,42,44];
        steps.forEach(function (n,i) { place(n,sizes[i], n === valueLabel ? 19 : 15); });
        var right = W-22*s-205*u;
        box(shareLabel,x,y,right-x-4*u,36*s,15*u);
        box(museumBtn,right,y,94*u,36*s,15*u);
        box(equalBtn,right+101*u,y,104*u,36*s,15*u);
    }
    function mark(i, p) {
        var n = marks[i], a = pos(p), active = selected === i;
        var diameter = Math.max(10, Math.round(W*(castle ? (active ? .022 : .0165) : (active ? .016 : .0118))));
        box(n, W*(.5+a[0]/spanX)-diameter/2, H*(.5+a[1]/spanY)-diameter/2, diameter, diameter);
        n.style.zIndex = active ? "3" : "1";
        n.style.backgroundColor = active ? "#ad245f" : p[2] === 0 ? "#65747b" : area(p) === 3 ? "#eb920d" : "#0754cc";
        n.style.border = (active ? "3px" : "2px") + " solid #ffffff";
        n.style.boxShadow = "0 0 0 1px #132f43";
    }
    function draw() {
        while (marks.length > draft.length) layer.removeChild(marks.pop());
        var counts = [0,0,0,0], raw = encode(), dirty = raw !== saved || damaged;
        for (var i = 0; i < draft.length; i++) {
            if (!marks[i]) {
                var item = node("div", layer, "point-" + i);
                item.style.borderRadius = "50%";
                item.style.pointerEvents = "none";
                marks.push(item);
            }
            counts[area(draft[i])]++;
            mark(i, draft[i]);
        }
        if (row.dirty !== dirty) {
            row.dirty = dirty;
            if (!list.active) arrange();
        }
        title.textContent = (imperial ? tr("Kaiserburg Nürnberg","Nuremberg Imperial Castle") : palace ? tr("Schloss Ehrenburg","Ehrenburg Palace") : castle ? tr("Schloss Callenberg","Callenberg Castle") :
            site === "Veste" ? tr("Veste Coburg","Coburg Fortress") : site) +
            tr("   /   Hofziele","   /   Visitor stops") + (dirty ? "  *" : "");
        launcher.textContent = (site === "Veste" ? tr("Veste","Fortress") : site) +
            tr(" · Hofziele"," · Stops") + (dirty ? " *" : "");
        var zones = imperial ? imperialZones() : palace ? palaceZones() : castle ? (german ? ["Mauer","Schloss","Brunnen","Unterhof"] : ["Wall","Castle","Fountain","Lower yard"]) :
            (german ? ["Westhof","Osthof","Bastei","Terrasse"] : ["West","East","Bastion","Terrace"]);
        summary.textContent = zones.map(function(label,i){return label+" "+counts[i];}).join("   ·   ");
        saveBtn.textContent = geometry(raw) === geometry(saved) ? tr("Speichern","Save") : tr("Ziele übernehmen","Apply stops");
        drawBanks();
        drawControls();
        lock(undoBtn, !undo.length);
        lock(deleteBtn, selected < 0 || draft.length <= 1);
        lock(clearBtn, counts[3] === 0 || counts[3] === draft.length);
        lock(resetBtn, raw === standard);
        lock(saveBtn, !dirty || !regularTotal);
        if (!regularTotal) help();
    }
    function remove(i) {
        if (i < 0 || draft.length === 1) return;
        var old = encode();
        draft.splice(i, 1); selected = -1; remember(old); draw(); help();
    }
    function down(e) {
        if (writing || drag) return;
        halt(e);
        var pt = pointer(e), index = hit(pt);
        if (e.button === 2) { remove(index); return; }
        if (e.button !== 0) return;
        if (door && dist(pt,door) < Math.pow((castle ? Math.max(.61,500/W) : Math.max(2.25,2680/W)), 2) &&
                (index < 0 || dist(pt,door) < dist(pt,pos(draft[index])))) {
            selected = museum;
            draw(); help();
            return;
        }
        selected = index;
        if (index >= 0) {
            drag = { start:pt, before:encode(), point:draft[index], moved:false };
        } else {
            var target = nearest(pt);
            if (!target) { draw(); say(tr("Wähle einen türkis markierten Weg.", "Choose a turquoise path."), amber); return; }
            if (draft.length >= (castle || palace || imperial ? 120 : 240) || !free(target,-1)) { draw(); say(tr("Hier ist kein Platz für einen weiteren Punkt.", "No room for another stop here."), amber); return; }
            var prev = encode();
            selected = draft.push([target[0],target[1],normal])-1;
            remember(prev);
        }
        draw(); help();
    }
    function move(e) {
        if (!drag) return;
        halt(e);
        var pt = pointer(e);
        if (!drag.moved && dist(pt,drag.start) < (castle ? .0324 : .16)) return;
        drag.moved = true;
        var target = nearest(pt);
        if (!target || !free(target,selected)) {
            drag.valid = false;
            say(tr("Loslassen setzt den Punkt zurück. Wähle eine freie Stelle auf dem Weg.", "Release to cancel or choose a free spot on a path."), amber);
            return;
        }
        drag.valid = true;
        draft[selected] = [target[0],target[1],drag.point[2]];
        mark(selected,draft[selected]);
        var a = area(target);
        var labels = imperial ? imperialZones() : palace ? palaceZones() : castle ? (german ? ["Gartenmauer","Schloss","Brunnen","Unterhof"] : ["Garden wall","Castle","Fountain","Lower yard"]) :
            (german ? ["Westhof","Osthof","Hohe Bastei","Burgschänke"] : ["West courtyard","East courtyard","High bastion","Tavern"]);
        say(labels[a] +
            tr("   ·   Zum Platzieren loslassen", "   ·   Release to place"), aqua);
    }
    function finish(cancel) {
        if (!drag) return;
        if (cancel || !drag.valid) draft[selected] = drag.point;
        else remember(drag.before);
        drag = null; draw(); help();
    }
    function up(e) { if (drag && e.button === 0) { halt(e); finish(false); } }
    function geometry(raw) {
        return raw.split(/[~|]/)[0].split(",").map(function (row) {return row.split(":").slice(0,2).join(":");}).join(",");
    }
    function result(code) {
        if (disposed || !pending || code === "queued") return;
        var op = pending;
        pending = null;
        writing = false;
        if (code === "ok") { op.done(); return; }
        if (code === "saved" || code === "applied") {
            saved = op.value;
            damaged = false;
            draw();
            if (code === "applied") say(tr("Ziele übernommen. Gebäude im Spiel-Editor speichern und Stadt neu laden.",
                "Stops applied. Save the building in the game editor and reload the city."),aqua);
            else say(tr("Gewichte gespeichert. Neu gesetzte Bänke auch im Gebäude speichern. Stadt neu laden.",
                "Weights saved. Save new benches with the building, then reload the city."),aqua);
        } else if (code === "invalid") say(tr("Abstände und Gewichte prüfen.", "Check stop spacing and weights."),amber);
        else if (code === "stale") say(tr("Auswahl geändert. Bänke prüfen und erneut speichern.", "Selection changed. Check benches and save again."),amber);
        else if (code === "locked") say(tr("Gebäude schreibgeschützt. Hier lassen sich nur Gewichte ändern.",
            "Building is read-only. Only weights can be changed."),amber);
        else if (code === "inactive") say(tr("Hofeditor ist nicht aktiv.", "The courtyard editor is inactive."),amber);
        else say(tr("Speichern fehlgeschlagen. Prüfe Hofziele.txt unter ModsData.", "Save failed. Check Hofziele.txt under ModsData."),amber);
    }
    function call(arg, callback) {
        var op = {done:callback,value:encode()};
        writing = true;
        pending = op;
        function done(code) { if (pending === op) result(code); }
        try { window.engine.call(callName,arg).then(done,function(){done("error");}); }
        catch (err) { done("error"); }
    }
    function commit() {
        call(revision + "/" + encode());
    }
    function toggle() {
        visibleBtn.textContent = visible ? tr("3D an", "3D on") : tr("3D aus", "3D off");
        visibleBtn.style.color = visible ? aqua : light;
    }
    // Jede Vorlage hat ihre eigene Sitzung. Nur die erste zeichnet die gemeinsame Leiste.
    function arrange() {
        var pages = Math.ceil(list.rows.length / pageSize);
        list.page = Math.max(0, Math.min(list.page, pages-1));
        var dirty = list.rows.some(function (item) { return item.dirty; });
        list.rows.forEach(function (item, index) { item.layout(index, pages, dirty); });
    }
    function layoutRow(index, pages, dirty) {
        var w = window.innerWidth, h = window.innerHeight, s = scale;
        var gameScale = Math.max(1,h/1080);
        var left = Math.min(w/2-487*s, w/2-278*gameScale-212*s);
        var bottom = h-Math.max(68*gameScale,136*gameScale-72*s);
        if (left < 12*s) bottom = h-136*gameScale;
        // Links neben den Editorwerkzeugen, bei schmalen Fenstern über ihren beiden Zeilen.
        if (left >= (12+212+6)*s) left -= (212+6)*s;
        else {
            left = Math.max(12*s,left);
            bottom -= 4*36*s;
        }
        var slot = index - list.page*pageSize;
        menu.style.display = !list.active && !list.folded && slot >= 0 && slot < pageSize ? "flex" : "none";
        box(menu,left,bottom-(67+36*(index%pageSize))*s,212*s,31*s);
        box(launcher,0,0,155*s,31*s,12*s); box(visibleBtn,160*s,0,52*s,31*s,12*s);
        if (index !== 0) return;
        if (!foldBtn) {
            foldBtn = action(root,"fold","",function () { list.folded = !list.folded; arrange(); });
            prevPage = action(root,"page-prev","‹",function () { --list.page; arrange(); });
            nextPage = action(root,"page-next","›",function () { ++list.page; arrange(); });
        }
        var paged = !list.folded && pages > 1, y = bottom-31*s;
        foldBtn.style.display = list.active ? "none" : "flex";
        foldBtn.textContent = (list.folded ? "+  " : "−  ") + tr("Hofziele",paged ? "Stops" : "Visitor stops") +
            " (" + list.rows.length + ")" + (dirty ? " *" : "") + (paged ? "   " + (list.page+1) + "/" + pages : "");
        foldBtn.style.color = dirty ? amber : light;
        box(foldBtn,left,y,(paged ? 140 : 212)*s,31*s,(paged ? 11 : 13)*s);
        prevPage.style.display = nextPage.style.display = paged && !list.active ? "flex" : "none";
        box(prevPage,left+145*s,y,31*s,31*s,20*s);
        box(nextPage,left+181*s,y,31*s,31*s,20*s);
        lock(prevPage,list.page === 0);
        lock(nextPage,list.page === pages-1);
    }
    function resize() {
        var w = window.innerWidth, h = window.innerHeight;
        scale = Math.max(.65, Math.min(1.7, w/1440, h/880));
        var s = scale;
        W = Math.round(Math.min(w-50*s,(h-250*s)/ratio,1410*s)); H = Math.round(W*ratio);
        var sx = (w-W)*.5, sy = (h-H-220*s)*.5;
        box(panel,0,0,w,h);
        box(board.parentNode,sx,sy,W,H+220*s);
        var u = Math.min(s,(W-86*s)/870), bx = 22*s + 276*u;
        box(title,22*s,0,270*u,66*s,16*u);
        box(prevBank,bx,15*s,35*u,36*s,23*u);
        box(bankBtn,bx+39*u,15*s,117*u,36*s,14*u);
        box(nextBank,bx+160*u,15*s,35*u,36*s,23*u);
        box(summary,bx+207*u,0,W-bx-207*u-70*s,66*s,14*u);
        box(document.getElementById(prefix + "-close"),W-54*s,14*s,38*s,38*s,25*s);
        box(board,0,66*s,W,H); box(map,0,0,W,H); box(layer,0,0,W,H);
        box(bankLayer,0,0,W,H);
        sizeControls(s);
        box(message,22*s,H+122*s,W-44*s,39*s,15*u);
        var y = H+165*s;
        box(undoBtn,22*s,y,133*s,38*s,15*s); box(deleteBtn,164*s,y,106*s,38*s,15*s);
        var resetLeft = 462*s, resetWidth = 124*s, saveLeft = W-189*s;
        box(clearBtn,279*s,y,174*s,38*s,15*s); box(resetBtn,resetLeft,y,resetWidth,38*s,15*s);
        box(saveBtn,saveLeft,y,167*s,38*s,16*s);
        var labelLeft = resetLeft+resetWidth+8*s, space = saveLeft-labelLeft-8*s;
        var versionSize = Math.min(12*s,space/(.7*versionLabel.textContent.length));
        versionLabel.style.display = versionSize >= 10*s ? "flex" : "none";
        box(versionLabel,labelLeft,y,Math.max(0,space),38*s,Math.max(1,versionSize));
        draw();
        arrange();
    }
    function open() {
        opened = true; root.style.zIndex="4020";
        list.active = row;
        panel.style.display="flex";
        if (drawRoutes) sketch();
        resize(); help();
    }
    function close() {
        finish(true);
        opened = false; root.style.zIndex="3990";
        if (list.active === row) list.active = null;
        panel.style.display="none"; arrange();
    }
    function key(e) {
        if (!opened || writing) return;
        if (e.key === "Escape" || e.keyCode === 27) { halt(e); if (drag) finish(true); else close(); }
        if (!drag && (e.key === "Delete" || e.keyCode === 46)) { halt(e); remove(selected); }
    }
    function blur() { finish(true); }
    function dispose() {
        if (disposed) return;
        disposed = true;
        window.removeEventListener("resize",resize);
        window.removeEventListener("blur",blur);
        document.removeEventListener("keydown",key,true);
        document.removeEventListener("mousemove",move,true);
        document.removeEventListener("mouseup",up,true);
        if (root && root.parentNode) root.parentNode.removeChild(root);
        if (list.active === row) list.active = null;
        var index = list.rows.indexOf(row);
        if (index >= 0) list.rows.splice(index,1);
        if (list.rows.length) arrange();
        else delete window.__fhbCourtList;
        delete window[global];
    }
    function locale(de) {
        german = de;
        undoBtn.textContent = tr("Rückgängig","Undo");
        deleteBtn.textContent = tr("Löschen","Delete");
        clearBtn.textContent = imperial ? tr("Burghof leeren","Clear inner court") : palace ? tr("Alten Hof leeren","Clear old court") : castle ? tr("Unterhof leeren","Clear lower yard") : tr("Terrasse leeren","Clear terrace");
        resetBtn.textContent = tr("Standard","Default");
        saveBtn.textContent = tr("Speichern","Save");
        toggle(); draw(); help();
        if (!opened) close();
    }
    window[global] = { dispose:dispose, locale:locale, benches:updateBenches, result:result };
    function prune() {
        var active = {};
        banks.forEach(function (b) { if (bankWeights[b[0]] !== undefined) active[b[0]] = bankWeights[b[0]]; });
        bankWeights = active;
    }
    draft = parse(standard); prune(); standard = encode();
    draft = parse(saved); prune(); saved = encode();
    prepare();
    root = node("div",document.body,"root");
    root.style.left="0px"; root.style.top="0px"; root.style.width="100%"; root.style.height="100%";
    root.style.pointerEvents="none"; root.style.zIndex="4000";
    menu = node("div",root,"menu");
    launcher = action(menu,"open","",open,true);
    visibleBtn = action(menu,"visible","3D",function(){call(visible ? "hide" : "show",function(){visible = !visible; toggle();});});
    panel = node("div",root,"panel");
    panel.style.backgroundColor="rgba(5,15,21,0.68)"; panel.style.pointerEvents="auto";
    var frame = node("div",panel,"frame");
    frame.style.backgroundColor=navy; frame.style.borderRadius="12px";
    title=node("div",frame,"title"); title.style.fontWeight="700";
    summary=node("div",frame,"summary"); summary.style.justifyContent="flex-end"; summary.style.color=aqua;
    action(frame,"close","×",close);
    board=node("div",frame,"board");
    board.style.cursor="crosshair"; board.style.backgroundColor="#e1e6dd"; board.style.pointerEvents="auto";
    map=node("img",board,"map");
    map.style.pointerEvents="none"; map.draggable=false;
    function sketch() {
        if (routes || disposed) return;
        // Einmal in Kartenkoordinaten aufbauen. Prozentwerte skalieren mit dem Bild.
        routes = node("div", board, "routes");
        routes.style.left = routes.style.top = "0px";
        routes.style.width = routes.style.height = "100%";
        routes.style.pointerEvents = "none";
        routes.style.overflow = "hidden";
        routes.style.zIndex = "0";
        var unit = spanX/1920, n = 0, walks = [], passages = [], dashes = [];
        function stroke(parts, width, color) {
            var h = width*unit;
            parts.forEach(function (p) {
                var dx = p[2]-p[0], dy = p[3]-p[1], w = Math.sqrt(dx*dx+dy*dy)+h;
                var st = node("div",routes,"path-"+n++).style;
                st.pointerEvents = "none";
                st.backgroundColor = color;
                st.borderRadius = "32px";
                st.left = (50+50*(p[0]+p[2]-w)/spanX)+"%";
                st.top = (50+50*(p[1]+p[3]-h)/spanY)+"%";
                st.width = 100*w/spanX+"%";
                st.height = 100*h/spanY+"%";
                st.transform = "rotate("+(Math.atan2(dy,dx)*180/Math.PI).toFixed(4)+"deg)";
            });
        }
        links.forEach(function (c,i) {
            if (!c) return;
            // Gerade Stücke bleiben ganz. Enge Bögen feiner unterteilen.
            function bend(j) {
                var x = c[j]-2*c[j+2]+c[j+4], y = c[j+1]-2*c[j+3]+c[j+5];
                return Math.sqrt(x*x+y*y);
            }
            var steps = Math.max(1,Math.ceil(Math.sqrt(2*Math.max(bend(0),bend(2))/unit)));
            var a = pos([i,0]), phase = 0;
            for (var k=1; k<=steps; k++) {
                var b = pos([i,1000*k/steps]);
                if (dist(a,b) === 0) continue;
                var line = [a[0],a[1],b[0],b[1]];
                if (c[9] > 0) walks.push(line);
                else {
                    passages.push(line);
                    // Strichabstand entlang der Kurve über die Teilstücke hinweg beibehalten.
                    var length = Math.sqrt(dist(a,b))/unit;
                    for (var t = -phase; t < length; t += 19) {
                        if (t+10 <= 0) continue;
                        var start = Math.max(0,t)/length, end = Math.min(1,(t+10)/length);
                        var dx = b[0]-a[0], dy = b[1]-a[1];
                        dashes.push([a[0]+dx*start,a[1]+dy*start,a[0]+dx*end,a[1]+dy*end]);
                    }
                    phase = (phase+length)%19;
                }
                a = b;
            }
        });
        // Jede Farbe als durchgehende Ebene, damit Kreuzungen keine Quernähte haben.
        stroke(passages,10,"#fffef5");
        stroke(dashes,5.5,"#506772");
        stroke(walks,15.5,"#102f3a");
        stroke(walks,12.5,"#f4ffff");
        stroke(walks,8.5,"#00a4a6");
    }
    map.onerror=function(){
        map.style.display="none";
        drawRoutes=true;
        if (opened && !disposed) { sketch(); drawControls(); }
    };
    layer=node("div",board,"points"); layer.style.pointerEvents="none";
    doorPin=node("div",board,"door");
    doorPin.style.border="2px solid #ffffff"; doorPin.style.borderRadius="50%";
    doorPin.style.pointerEvents="none"; doorPin.style.boxShadow="0 0 0 1px #132f43";
    bankLayer=node("div",board,"benches"); bankLayer.style.pointerEvents="none";
    prevBank=action(frame,"bench-prev","‹",function(){ chooseBank(selected < museum ? -4-selected : banks.length-1); });
    bankBtn=action(frame,"benches-toggle","",function(){
        showBanks=!showBanks;
        if (!showBanks && selected < museum) selected=-1;
        draw(); help();
        if (!showBanks) say(tr("Banksymbole ausgeblendet. Die Gewichte bleiben aktiv.","Bench icons hidden. Weights remain active."));
    });
    nextBank=action(frame,"bench-next","›",function(){ chooseBank(selected < museum ? -2-selected : 0); });
    message=node("div",frame,"message");
    var versionLabel=node("div",frame,"version","Core "+coreVersion);
    versionLabel.style.justifyContent="center";
    versionLabel.style.color=muted;
    versionLabel.style.pointerEvents="none";
    makeControls();
    undoBtn=action(frame,"undo","",function(){draft=parse(undo.pop());selected=-1;draw();help();});
    deleteBtn=action(frame,"delete","",function(){remove(selected);});
    clearBtn=action(frame,"court","",function(){
        var prev=encode();
        draft=draft.filter(function(p){return area(p)!==3;});
        remember(prev);selected=-1;draw();help();
    });
    resetBtn=action(frame,"default","",function(){
        var prev=encode();draft=parse(standard);prune();remember(prev);selected=-1;draw();help();
    });
    saveBtn=action(frame,"save","",commit,true);
    layer.style.zIndex="1"; doorPin.style.zIndex="2"; bankLayer.style.zIndex="3";
    board.addEventListener("mousedown",down);
    panel.addEventListener("contextmenu",halt);
    panel.addEventListener("wheel",halt);
    panel.addEventListener("mousedown",halt);
    document.addEventListener("mousemove",move,true);
    document.addEventListener("mouseup",up,true);
    document.addEventListener("keydown",key,true);
    window.addEventListener("resize",resize);
    window.addEventListener("blur",blur);
    map.src="coui://fhbcourts/" + site + ".jpg";
    window.__fhbCourtList = list;
    list.rows.push(row);
    resize(); locale(german);
})(/*COURT_ARGUMENTS*/);
