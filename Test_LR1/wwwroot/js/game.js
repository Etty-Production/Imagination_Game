(() => {
    'use strict';

    const canvas = document.getElementById('game-canvas');
    if (!canvas) {
        return;
    }

    const context = canvas.getContext('2d', { alpha: false });
    if (!context) {
        return;
    }

    const byId = (id) => document.getElementById(id);
    const ui = {
        speedValue: byId('speed-value'),
        speedFill: byId('speed-fill'),
        speedPanel: byId('speed-panel'),
        distanceValue: byId('distance-value'),
        livesValue: byId('lives-value'),
        raceTime: byId('race-time'),
        roomLabel: byId('room-label'),
        connectionStatus: byId('connection-status'),
        connectionText: byId('connection-text'),
        aliveCount: byId('alive-count'),
        leaderboardList: byId('leaderboard-list'),
        phaseBanner: byId('phase-banner'),
        phaseKicker: byId('phase-kicker'),
        phaseTitle: byId('phase-title'),
        phaseSub: byId('phase-sub'),
        spectatorBanner: byId('spectator-banner'),
        killFeed: byId('kill-feed'),
        joinOverlay: byId('join-overlay'),
        joinStatus: byId('join-status'),
        joinLoader: byId('join-loader'),
        btnRetry: byId('btn-retry'),
        btnOpenRooms: byId('btn-open-rooms'),
        roomModal: byId('room-modal'),
        roomList: byId('room-list'),
        roomError: byId('room-error'),
        btnRooms: byId('btn-rooms'),
        btnCloseRooms: byId('btn-close-rooms'),
        btnQuick: byId('btn-quick'),
        btnCreate: byId('btn-create'),
        btnRefresh: byId('btn-refresh')
    };

    const PLAYER_COLORS = [
        '#ff5a1f', '#25c3ff', '#ffd23f', '#8cff57', '#ff4f9a',
        '#a78bfa', '#ff8a3d', '#22d3ee', '#fb7185', '#84cc16'
    ];

    const INTERPOLATION_DELAY = 0.1;
    const WORLD_RENDER_RANGE = 3800;
    const ROAD_SAMPLE_STEP = 80;

    const DEFAULT_WORLD = {
        seed: 1,
        phaseA: 0,
        phaseB: 0,
        roadHalfWidth: 180,
        laneWidth: 90,
        laneCount: 4,
        segmentLength: 240,
        maxSpeed: 820
    };

    const state = {
        connection: null,
        joined: false,
        myId: null,
        roomId: null,
        roomName: '',
        latest: null,
        snapshots: [],
        clockOffset: null,
        roundNumber: null,
        world: { ...DEFAULT_WORLD },
        cam: { x: 0, y: 0, angle: 0, initialized: false, targetId: null },
        lastSpectateId: null,
        input: { left: false, right: false, throttle: false, brake: false },
        particles: [],
        aliveById: new Map(),
        livesById: new Map(),
        destroyedBands: new Set(),
        roomList: [],
        forceSnapNext: true,
        raceFlashUntil: 0,
        phaseSeen: '',
        shake: 0,
        damageFlashUntil: 0,
        lastLeaderboardAt: 0
    };

    const viewport = { width: 0, height: 0, dpr: 1 };
    const obstacleCache = { key: '', bands: new Map() };
    const roadsideCache = { key: '', bands: new Map() };

    let lastFrameAt = performance.now();

    // ---------------------------------------------------------------------
    // Процедурный мир. Генератор препятствий обязан совпадать с World.cs.
    // ---------------------------------------------------------------------

    function mix32(value) {
        value = value >>> 0;
        value ^= value >>> 16;
        value = Math.imul(value, 0x7feb352d) >>> 0;
        value ^= value >>> 15;
        value = Math.imul(value, 0x846ca68b) >>> 0;
        value ^= value >>> 16;
        return value >>> 0;
    }

    function makeRng(initialState) {
        let value = initialState >>> 0;
        if (value === 0) {
            value = 0x9e3779b9;
        }

        const next = () => {
            value = (value ^ (value << 13)) >>> 0;
            value = (value ^ (value >>> 17)) >>> 0;
            value = (value ^ (value << 5)) >>> 0;
            return value;
        };

        return {
            next,
            rand: () => next() / 4294967296
        };
    }

    function roadCenter(y, world) {
        return 260 * Math.sin(y * 0.00035 + world.phaseA)
             + 110 * Math.sin(y * 0.0011 + world.phaseB);
    }

    function generateBand(world, bandIndex) {
        // Зеркало WorldGenerator.GenerateBand: только чётные полосы,
        // часть полос пустая, не больше одного препятствия на полосу.
        if (bandIndex < 4 || (bandIndex & 1) !== 0) {
            return [];
        }

        const seedPart = mix32(world.seed >>> 0);
        const bandPart = mix32((Math.imul(bandIndex, 0x9E3779B1) + 0x85EBCA6B) >>> 0);
        const rng = makeRng(mix32((seedPart ^ bandPart) >>> 0));

        if (rng.rand() >= 0.72) {
            return [];
        }

        const lane = rng.next() % world.laneCount;
        const bandStart = bandIndex * world.segmentLength;

        const yRoll = rng.rand();
        const kindRoll = rng.rand();
        const jitterRoll = rng.rand();

        const y = bandStart + 70 + yRoll * (world.segmentLength - 150);
        let kind;
        if (kindRoll < 0.42) {
            kind = 'cone';
        } else if (kindRoll < 0.72) {
            kind = 'barrier';
        } else if (kindRoll < 0.90) {
            kind = 'car';
        } else {
            kind = 'truck';
        }

        let width = 30;
        let height = 30;
        if (kind === 'barrier') {
            width = 124;
            height = 32;
        } else if (kind === 'car') {
            width = 72;
            height = 132;
        } else if (kind === 'truck') {
            width = 96;
            height = 190;
        }

        const x = roadCenter(y, world)
            + (lane - (world.laneCount - 1) / 2) * world.laneWidth
            + (jitterRoll - 0.5) * 30;

        return [{ x, y, width, height, kind }];
    }

    function getBand(world, index) {
        const key = `${world.seed}|${world.phaseA}|${world.phaseB}|${world.segmentLength}|${world.laneWidth}|${world.laneCount}`;
        if (obstacleCache.key !== key) {
            obstacleCache.key = key;
            obstacleCache.bands.clear();
        }

        let band = obstacleCache.bands.get(index);
        if (!band) {
            band = generateBand(world, index);
            obstacleCache.bands.set(index, band);
        }

        return band;
    }

    function generateRoadsideBand(world, index) {
        const bandLength = 320;
        const seedPart = mix32(world.seed >>> 0);
        const bandPart = mix32((Math.imul(index, 0x27D4EB2F) + 0x165667B1) >>> 0);
        const rng = makeRng(mix32((seedPart ^ bandPart) >>> 0));

        const count = 2 + (rng.rand() < 0.65 ? 1 : 0);
        const items = [];

        for (let i = 0; i < count; i++) {
            const side = rng.rand() < 0.5 ? -1 : 1;
            const kindRoll = rng.rand();
            const y = index * bandLength + rng.rand() * bandLength;
            const offset = world.roadHalfWidth + 55 + rng.rand() * 330;
            const size = 14 + rng.rand() * 26;

            items.push({
                x: roadCenter(y, world) + side * offset,
                y,
                size,
                kind: kindRoll < 0.62 ? 'tree' : kindRoll < 0.84 ? 'rock' : 'lamp'
            });
        }

        return items;
    }

    function getRoadsideBand(world, index) {
        const key = `${world.seed}|${world.phaseA}|${world.phaseB}|${world.roadHalfWidth}`;
        if (roadsideCache.key !== key) {
            roadsideCache.key = key;
            roadsideCache.bands.clear();
        }

        let band = roadsideCache.bands.get(index);
        if (!band) {
            band = generateRoadsideBand(world, index);
            roadsideCache.bands.set(index, band);
        }

        return band;
    }

    // ---------------------------------------------------------------------
    // Вспомогательные функции.
    // ---------------------------------------------------------------------

    function clamp(value, min, max) {
        return Math.max(min, Math.min(max, value));
    }

    function lerp(a, b, t) {
        return a + (b - a) * t;
    }

    function normalizeAngle(angle) {
        angle %= Math.PI * 2;
        if (angle > Math.PI) {
            angle -= Math.PI * 2;
        } else if (angle < -Math.PI) {
            angle += Math.PI * 2;
        }
        return angle;
    }

    function angleDelta(from, to) {
        return normalizeAngle(to - from);
    }

    function lerpAngle(a, b, t) {
        return a + angleDelta(a, b) * t;
    }

    function colorOf(index) {
        return PLAYER_COLORS[Math.abs(index) % PLAYER_COLORS.length];
    }

    function setText(element, value) {
        if (element && element.textContent !== value) {
            element.textContent = value;
        }
    }

    function formatNumber(value) {
        return Math.round(value).toLocaleString('ru-RU');
    }

    function formatTime(seconds) {
        const safe = Math.max(0, Math.floor(seconds || 0));
        const minutes = Math.floor(safe / 60).toString().padStart(2, '0');
        const rest = (safe % 60).toString().padStart(2, '0');
        return `${minutes}:${rest}`;
    }

    function roundedRectPath(ctx, x, y, width, height, radius) {
        const r = Math.min(radius, width / 2, height / 2);
        ctx.beginPath();
        ctx.moveTo(x + r, y);
        ctx.lineTo(x + width - r, y);
        ctx.quadraticCurveTo(x + width, y, x + width, y + r);
        ctx.lineTo(x + width, y + height - r);
        ctx.quadraticCurveTo(x + width, y + height, x + width - r, y + height);
        ctx.lineTo(x + r, y + height);
        ctx.quadraticCurveTo(x, y + height, x, y + height - r);
        ctx.lineTo(x, y + r);
        ctx.quadraticCurveTo(x, y, x + r, y);
        ctx.closePath();
    }

    function resizeCanvas() {
        const dpr = Math.min(window.devicePixelRatio || 1, 2);
        const width = Math.max(1, window.innerWidth);
        const height = Math.max(1, window.innerHeight);
        const pixelWidth = Math.round(width * dpr);
        const pixelHeight = Math.round(height * dpr);

        if (canvas.width !== pixelWidth || canvas.height !== pixelHeight) {
            canvas.width = pixelWidth;
            canvas.height = pixelHeight;
        }

        viewport.width = width;
        viewport.height = height;
        viewport.dpr = dpr;
    }

    function getScale() {
        return clamp(Math.min(viewport.width, viewport.height) / 1000, 0.44, 1.08);
    }

    function worldToScreen(x, y, scale) {
        const cam = state.cam;
        const dx = x - cam.x;
        const dy = y - cam.y;
        const cos = Math.cos(cam.angle);
        const sin = Math.sin(cam.angle);

        return {
            x: viewport.width / 2 + scale * (dx * cos - dy * sin),
            y: viewport.height / 2 + scale * (-dx * sin - dy * cos)
        };
    }

    // ---------------------------------------------------------------------
    // Снимки состояния и интерполяция.
    // ---------------------------------------------------------------------

    function applySnapshotWorld(snapshot) {
        state.world = {
            seed: snapshot.seed,
            phaseA: snapshot.phaseA,
            phaseB: snapshot.phaseB,
            roadHalfWidth: snapshot.roadHalfWidth,
            laneWidth: snapshot.laneWidth,
            laneCount: snapshot.laneCount,
            segmentLength: snapshot.segmentLength,
            maxSpeed: snapshot.maxSpeed
        };
    }

    function handleSnapshot(snapshot) {
        if (!snapshot || !Array.isArray(snapshot.players)) {
            return;
        }

        const now = performance.now() / 1000;
        state.latest = snapshot;
        state.roomId = snapshot.roomId || state.roomId;
        state.roomName = snapshot.roomName || state.roomName;
        applySnapshotWorld(snapshot);

        const sampleOffset = now - snapshot.serverTime;
        if (state.clockOffset === null || Math.abs(sampleOffset - state.clockOffset) > 1) {
            state.clockOffset = sampleOffset;
        } else {
            state.clockOffset += (sampleOffset - state.clockOffset) * 0.06;
        }

        if (state.roundNumber !== null && snapshot.roundNumber !== state.roundNumber) {
            state.roundNumber = snapshot.roundNumber;
            state.snapshots = [snapshot];
            state.particles.length = 0;
            state.aliveById.clear();
            state.livesById.clear();
            state.destroyedBands = new Set();
            state.forceSnapNext = true;
            state.lastSpectateId = null;
            state.phaseSeen = '';
        } else {
            state.roundNumber = snapshot.roundNumber;
            state.snapshots.push(snapshot);
        }

        state.destroyedBands = new Set(
            Array.isArray(snapshot.destroyedObstacles) ? snapshot.destroyedObstacles : []
        );

        if (state.snapshots.length > 60) {
            state.snapshots.splice(0, state.snapshots.length - 60);
        }

        state.snapshots.sort((a, b) => a.serverTime - b.serverTime);

        const currentIds = new Set(snapshot.players.map((player) => player.id));
        for (const player of snapshot.players) {
            const wasAlive = state.aliveById.get(player.id);
            const previousLives = state.livesById.get(player.id);

            if (wasAlive === true && player.alive === false) {
                handlePlayerDeath(player);
            } else if (previousLives !== undefined
                && player.lives < previousLives
                && player.alive) {
                handleLifeLost(player);
            }

            state.aliveById.set(player.id, player.alive);
            state.livesById.set(player.id, player.lives);
        }

        for (const id of Array.from(state.aliveById.keys())) {
            if (!currentIds.has(id)) {
                state.aliveById.delete(id);
                state.livesById.delete(id);
            }
        }

        updateSnapshotUi(snapshot, now);
    }

    function buildRenderFrame() {
        const buffer = state.snapshots;
        if (buffer.length === 0) {
            return null;
        }

        const now = performance.now() / 1000;
        const offset = state.clockOffset ?? (now - buffer[buffer.length - 1].serverTime);
        const targetTime = now - offset - INTERPOLATION_DELAY;

        let older = buffer[0];
        let newer = buffer[buffer.length - 1];

        for (let i = 0; i < buffer.length; i++) {
            if (buffer[i].serverTime <= targetTime) {
                older = buffer[i];
                newer = buffer[i + 1] || buffer[i];
            } else {
                break;
            }
        }

        const span = newer.serverTime - older.serverTime;
        const t = span > 0 ? clamp((targetTime - older.serverTime) / span, 0, 1) : 1;
        const olderById = new Map(older.players.map((player) => [player.id, player]));
        const players = new Map();

        for (const player of newer.players) {
            const previous = olderById.get(player.id);
            if (!previous) {
                players.set(player.id, { ...player });
                continue;
            }

            players.set(player.id, {
                ...player,
                x: lerp(previous.x, player.x, t),
                y: lerp(previous.y, player.y, t),
                angle: lerpAngle(previous.angle, player.angle, t),
                speed: lerp(previous.speed, player.speed, t)
            });
        }

        return { players, snapshot: newer, older, t };
    }

    // ---------------------------------------------------------------------
    // Камера и эффекты.
    // ---------------------------------------------------------------------

    function updateCamera(delta, frame) {
        if (!frame) {
            return;
        }

        const latest = state.latest;
        const players = frame.players;
        const me = state.myId ? players.get(state.myId) : null;

        let target = null;
        if (me && me.alive) {
            target = me;
        } else {
            const desiredId = latest?.leaderId || latest?.winnerId || state.lastSpectateId || me?.id || null;
            if (desiredId) {
                target = players.get(desiredId) || null;
            }

            if (!target) {
                for (const player of players.values()) {
                    if (player.alive) {
                        target = player;
                        break;
                    }
                }
            }

            if (!target) {
                target = me || players.values().next().value || null;
            }
        }

        if (!target) {
            return;
        }

        state.lastSpectateId = target.id;

        const lookAhead = target.alive ? 250 : 210;
        const desiredX = target.x + Math.sin(target.angle) * lookAhead;
        const desiredY = target.y + Math.cos(target.angle) * lookAhead;
        const desiredAngle = target.angle;
        const cam = state.cam;

        const shouldSnap = !cam.initialized
            || state.forceSnapNext
            || cam.targetId !== target.id
            || Math.hypot(desiredX - cam.x, desiredY - cam.y) > 1800;

        if (shouldSnap) {
            cam.x = desiredX;
            cam.y = desiredY;
            cam.angle = desiredAngle;
            cam.initialized = true;
            cam.targetId = target.id;
            state.forceSnapNext = false;
            return;
        }

        const positionBlend = 1 - Math.exp(-delta * 7.5);
        const angleBlend = 1 - Math.exp(-delta * 10);

        cam.x += (desiredX - cam.x) * positionBlend;
        cam.y += (desiredY - cam.y) * positionBlend;
        cam.angle = normalizeAngle(cam.angle + angleDelta(cam.angle, desiredAngle) * angleBlend);
    }

    function spawnExplosion(x, y, large) {
        const count = large ? 34 : 22;
        for (let i = 0; i < count; i++) {
            const angle = Math.random() * Math.PI * 2;
            const speed = (large ? 130 : 80) + Math.random() * 360;
            const life = 0.45 + Math.random() * 0.85;
            state.particles.push({
                x,
                y,
                vx: Math.cos(angle) * speed,
                vy: Math.sin(angle) * speed,
                size: 3 + Math.random() * 9,
                life,
                maxLife: life,
                color: Math.random() < 0.35 ? '#ffe08a' : Math.random() < 0.5 ? '#ff8a1f' : '#ff4b1f'
            });
        }

        for (let i = 0; i < 10; i++) {
            const angle = Math.random() * Math.PI * 2;
            const speed = 30 + Math.random() * 110;
            const life = 0.8 + Math.random() * 1.1;
            state.particles.push({
                x,
                y,
                vx: Math.cos(angle) * speed,
                vy: Math.sin(angle) * speed,
                size: 10 + Math.random() * 20,
                life,
                maxLife: life,
                color: '#6b706c'
            });
        }
    }

    function updateParticles(delta) {
        for (let i = state.particles.length - 1; i >= 0; i--) {
            const particle = state.particles[i];
            particle.life -= delta;
            if (particle.life <= 0) {
                state.particles.splice(i, 1);
                continue;
            }

            const drag = Math.exp(-delta * 2.2);
            particle.vx *= drag;
            particle.vy *= drag;
            particle.x += particle.vx * delta;
            particle.y += particle.vy * delta;
        }
    }

    function handlePlayerDeath(player) {
        spawnExplosion(player.x, player.y, true);

        if (player.id === state.myId) {
            state.shake = 1;
            state.damageFlashUntil = performance.now() + 320;
        } else {
            const distance = Math.hypot(player.x - state.cam.x, player.y - state.cam.y);
            state.shake = Math.max(state.shake, clamp(1 - distance / 1500, 0, 0.5));
        }

        addKillFeed(player, player.deathReason || 'разбился');
    }

    function handleLifeLost(player) {
        spawnExplosion(player.x, player.y, player.id === state.myId);

        if (player.id === state.myId) {
            state.shake = Math.max(state.shake, 0.7);
            state.damageFlashUntil = performance.now() + 220;
        }

        addKillFeed(player, `потерял жизнь (осталось ${player.lives})`);
    }

    function addKillFeed(player, text) {
        if (!ui.killFeed) {
            return;
        }

        const item = document.createElement('div');
        item.className = 'kill-feed-item';

        const name = document.createElement('b');
        name.textContent = player.name;

        const reason = document.createElement('span');
        reason.textContent = ` — ${text}`;

        item.append(name, reason);
        ui.killFeed.prepend(item);

        while (ui.killFeed.children.length > 4) {
            ui.killFeed.lastElementChild.remove();
        }

        window.setTimeout(() => {
            item.classList.add('leaving');
            window.setTimeout(() => item.remove(), 350);
        }, 4800);
    }

    // ---------------------------------------------------------------------
    // Отрисовка мира.
    // ---------------------------------------------------------------------

    function drawGround() {
        const world = state.world;
        const start = Math.floor((state.cam.y - WORLD_RENDER_RANGE - 400) / 400) * 400;
        const end = state.cam.y + WORLD_RENDER_RANGE + 400;

        for (let y = start; y < end; y += 400) {
            const stripe = Math.abs(Math.floor(y / 400)) % 2 === 0;
            context.fillStyle = stripe ? '#101c14' : '#122017';
            context.fillRect(state.cam.x - 4200, y, 8400, 400);
        }
    }

    function buildRoadPath(halfWidth) {
        const world = state.world;
        const start = Math.floor((state.cam.y - WORLD_RENDER_RANGE) / ROAD_SAMPLE_STEP) * ROAD_SAMPLE_STEP;
        const end = state.cam.y + WORLD_RENDER_RANGE;

        context.beginPath();
        let first = true;
        for (let y = start; y <= end; y += ROAD_SAMPLE_STEP) {
            const x = roadCenter(y, world);
            if (first) {
                context.moveTo(x - halfWidth, y);
                first = false;
            } else {
                context.lineTo(x - halfWidth, y);
            }
        }

        for (let y = end; y >= start; y -= ROAD_SAMPLE_STEP) {
            context.lineTo(roadCenter(y, world) + halfWidth, y);
        }

        context.closePath();
    }

    function drawRoad() {
        const world = state.world;
        const halfWidth = world.roadHalfWidth;

        buildRoadPath(halfWidth + 28);
        context.fillStyle = '#413a2f';
        context.fill();

        buildRoadPath(halfWidth);
        context.fillStyle = '#262a30';
        context.fill();

        const start = Math.floor((state.cam.y - WORLD_RENDER_RANGE) / ROAD_SAMPLE_STEP) * ROAD_SAMPLE_STEP;
        const end = state.cam.y + WORLD_RENDER_RANGE;

        // Швы асфальта помогают ощущать скорость.
        context.strokeStyle = 'rgba(255,255,255,0.045)';
        context.lineWidth = 1.5;
        const seamStart = Math.floor(start / 240) * 240;
        for (let y = seamStart; y < end; y += 240) {
            const center = roadCenter(y, world);
            context.beginPath();
            context.moveTo(center - halfWidth, y);
            context.lineTo(center + halfWidth, y);
            context.stroke();
        }

        // Пунктир между полосами.
        context.strokeStyle = 'rgba(228,236,242,0.34)';
        context.lineWidth = 3.2;
        for (let lane = 1; lane < world.laneCount; lane++) {
            const offset = -halfWidth + lane * world.laneWidth;
            context.beginPath();
            for (let y = start; y < end; y += 92) {
                const y2 = y + 38;
                if (y2 > end) {
                    break;
                }
                context.moveTo(roadCenter(y, world) + offset, y);
                context.lineTo(roadCenter(y2, world) + offset, y2);
            }
            context.stroke();
        }

        // Сплошные края и красно-белые полосы обочины.
        context.lineWidth = 3.5;
        for (const side of [-1, 1]) {
            context.beginPath();
            for (let y = start; y <= end; y += 60) {
                const x = roadCenter(y, world) + side * (halfWidth - 4);
                if (y === start) {
                    context.moveTo(x, y);
                } else {
                    context.lineTo(x, y);
                }
            }
            context.strokeStyle = 'rgba(236,240,244,0.62)';
            context.stroke();
        }

        for (let y = start - (start % 72); y < end; y += 72) {
            const stripe = Math.abs(Math.floor(y / 72)) % 2 === 0;
            context.fillStyle = stripe ? 'rgba(226,88,36,0.62)' : 'rgba(232,236,235,0.5)';
            const center = roadCenter(y, world);
            context.fillRect(center - halfWidth - 24, y, 14, 34);
            context.fillRect(center + halfWidth + 10, y, 14, 34);
        }
    }

    function drawRoadside() {
        const world = state.world;
        const bandLength = 320;
        const first = Math.floor((state.cam.y - WORLD_RENDER_RANGE) / bandLength);
        const last = Math.ceil((state.cam.y + WORLD_RENDER_RANGE) / bandLength);

        for (let bandIndex = first; bandIndex <= last; bandIndex++) {
            const items = getRoadsideBand(world, bandIndex);
            for (const item of items) {
                if (item.kind === 'tree') {
                    drawTree(item.x, item.y, item.size);
                } else if (item.kind === 'rock') {
                    drawRock(item.x, item.y, item.size);
                } else {
                    drawLamp(item.x, item.y, item.size);
                }
            }
        }
    }

    function drawTree(x, y, size) {
        context.fillStyle = 'rgba(0,0,0,0.25)';
        context.beginPath();
        context.ellipse(x + 16, y - 16, size * 1.05, size * 0.55, 0.2, 0, Math.PI * 2);
        context.fill();

        context.fillStyle = '#3a2a1b';
        context.fillRect(x - 2.5, y - 4, 5, 16);

        context.fillStyle = '#1f4d2e';
        context.beginPath();
        context.arc(x, y, size, 0, Math.PI * 2);
        context.fill();

        context.fillStyle = '#2c6a3f';
        context.beginPath();
        context.arc(x - size * 0.22, y - size * 0.24, size * 0.62, 0, Math.PI * 2);
        context.fill();
    }

    function drawRock(x, y, size) {
        context.fillStyle = 'rgba(0,0,0,0.22)';
        context.beginPath();
        context.ellipse(x + 8, y - 8, size, size * 0.55, 0, 0, Math.PI * 2);
        context.fill();

        context.fillStyle = '#535a56';
        context.beginPath();
        context.moveTo(x - size, y + size * 0.55);
        context.lineTo(x - size * 0.5, y - size * 0.55);
        context.lineTo(x + size * 0.2, y - size * 0.8);
        context.lineTo(x + size, y + size * 0.35);
        context.lineTo(x + size * 0.4, y + size * 0.7);
        context.closePath();
        context.fill();

        context.fillStyle = 'rgba(255,255,255,0.08)';
        context.beginPath();
        context.moveTo(x - size * 0.35, y - size * 0.2);
        context.lineTo(x + size * 0.1, y - size * 0.6);
        context.lineTo(x + size * 0.35, y - size * 0.1);
        context.closePath();
        context.fill();
    }

    function drawLamp(x, y, size) {
        context.fillStyle = 'rgba(0,0,0,0.25)';
        context.beginPath();
        context.ellipse(x + 10, y - 10, size * 0.8, size * 0.45, 0, 0, Math.PI * 2);
        context.fill();

        context.strokeStyle = '#6b7069';
        context.lineWidth = 4;
        context.beginPath();
        context.moveTo(x, y);
        context.lineTo(x, y + size * 1.8);
        context.stroke();

        context.fillStyle = 'rgba(255,205,110,0.18)';
        context.beginPath();
        context.arc(x, y, size * 1.9, 0, Math.PI * 2);
        context.fill();

        context.fillStyle = '#ffd978';
        context.beginPath();
        context.arc(x, y, size * 0.55, 0, Math.PI * 2);
        context.fill();
    }

    function drawObstacles() {
        const world = state.world;
        const first = Math.floor((state.cam.y - WORLD_RENDER_RANGE) / world.segmentLength);
        const last = Math.ceil((state.cam.y + WORLD_RENDER_RANGE) / world.segmentLength);

        for (let bandIndex = first; bandIndex <= last; bandIndex++) {
            if (state.destroyedBands.has(bandIndex)) {
                continue;
            }

            const obstacles = getBand(world, bandIndex);
            for (const obstacle of obstacles) {
                drawObstacle(obstacle);
            }
        }
    }

    function drawObstacle(obstacle) {
        context.fillStyle = 'rgba(0,0,0,0.32)';
        roundedRectPath(
            context,
            obstacle.x - obstacle.width / 2 + 8,
            obstacle.y - obstacle.height / 2 - 8,
            obstacle.width,
            obstacle.height,
            8
        );
        context.fill();

        context.save();
        context.translate(obstacle.x, obstacle.y);

        if (obstacle.kind === 'cone') {
            context.fillStyle = '#f2761b';
            context.beginPath();
            context.moveTo(-obstacle.width / 2, obstacle.height / 2);
            context.lineTo(0, -obstacle.height / 2);
            context.lineTo(obstacle.width / 2, obstacle.height / 2);
            context.closePath();
            context.fill();

            context.fillStyle = 'rgba(255,255,255,0.85)';
            context.fillRect(-obstacle.width / 2 + 5, 2, obstacle.width - 10, 5);

            context.fillStyle = 'rgba(0,0,0,0.22)';
            context.fillRect(-obstacle.width / 2 - 3, obstacle.height / 2 - 3, obstacle.width + 6, 5);
        } else if (obstacle.kind === 'barrier') {
            context.fillStyle = '#3a3f44';
            roundedRectPath(context, -obstacle.width / 2, -obstacle.height / 2, obstacle.width, obstacle.height, 5);
            context.fill();

            context.fillStyle = '#ef7a1c';
            roundedRectPath(context, -obstacle.width / 2 + 4, -obstacle.height / 2 + 4, obstacle.width - 8, obstacle.height - 8, 3);
            context.fill();

            context.fillStyle = 'rgba(245,245,238,0.85)';
            for (let stripe = -obstacle.width / 2 + 16; stripe < obstacle.width / 2 - 10; stripe += 42) {
                context.fillRect(stripe, -obstacle.height / 2 + 6, 14, obstacle.height - 12);
            }
        } else if (obstacle.kind === 'car') {
            const palette = ['#6b7280', '#8a3b2d', '#3f5f8a', '#7a6a3a'];
            const color = palette[Math.abs(Math.round(obstacle.y / 17)) % palette.length];
            drawStaticVehicle(obstacle, color, false);
        } else {
            drawStaticVehicle(obstacle, '#b9b2a4', true);
        }

        context.restore();
    }

    function drawStaticVehicle(obstacle, color, truck) {
        const width = truck ? obstacle.width - 10 : obstacle.width - 12;
        const height = obstacle.height - 8;

        context.fillStyle = '#111417';
        const wheelWidth = 9;
        const wheelHeight = 20;
        for (const side of [-1, 1]) {
            for (const row of [-1, 1]) {
                context.fillRect(
                    side * (width / 2 + 2) - (side < 0 ? wheelWidth : 0),
                    row * (height / 2 - 25) - wheelHeight / 2,
                    wheelWidth,
                    wheelHeight
                );
            }
        }

        context.fillStyle = color;
        roundedRectPath(context, -width / 2, -height / 2, width, height, truck ? 7 : 9);
        context.fill();

        context.strokeStyle = 'rgba(0,0,0,0.35)';
        context.lineWidth = 1.5;
        context.stroke();

        if (truck) {
            context.fillStyle = 'rgba(30,32,35,0.6)';
            context.fillRect(-width / 2 + 6, -height / 2 + 8, width - 12, height * 0.45);
            context.fillStyle = 'rgba(255,255,255,0.18)';
            context.fillRect(-width / 2 + 8, height * 0.08, width - 16, height * 0.34);
        } else {
            context.fillStyle = 'rgba(164,218,244,0.65)';
            roundedRectPath(context, -width / 2 + 6, height * 0.1, width - 12, height * 0.2, 3);
            context.fill();

            context.fillStyle = 'rgba(0,0,0,0.2)';
            roundedRectPath(context, -width / 2 + 7, -height * 0.26, width - 14, height * 0.3, 4);
            context.fill();
        }

        context.fillStyle = 'rgba(255,224,140,0.8)';
        context.fillRect(-width / 2 + 7, height / 2 - 5, 9, 4);
        context.fillRect(width / 2 - 16, height / 2 - 5, 9, 4);
    }

    function drawCars(frame) {
        const players = Array.from(frame.players.values());
        players.sort((a, b) => {
            const da = Math.hypot(a.x - state.cam.x, a.y - state.cam.y);
            const db = Math.hypot(b.x - state.cam.x, b.y - state.cam.y);
            return db - da;
        });

        for (const player of players) {
            if (player.alive) {
                drawPlayerCar(player);
            } else {
                drawWreck(player);
            }
        }
    }

    function drawPlayerCar(player) {
        const isMe = player.id === state.myId;
        const color = colorOf(player.color);

        context.save();
        context.translate(player.x, player.y);
        context.rotate(-player.angle);

        context.fillStyle = 'rgba(0,0,0,0.38)';
        roundedRectPath(context, -22 + 7, -43 - 7, 44, 86, 11);
        context.fill();

        context.fillStyle = color;
        roundedRectPath(context, -21, -43, 42, 86, 10);
        context.fill();

        context.strokeStyle = isMe ? 'rgba(255,255,255,0.95)' : 'rgba(0,0,0,0.45)';
        context.lineWidth = isMe ? 3 : 1.6;
        context.stroke();

        context.fillStyle = 'rgba(8,10,12,0.34)';
        roundedRectPath(context, -13, -18, 26, 34, 5);
        context.fill();

        context.fillStyle = 'rgba(173,225,250,0.7)';
        roundedRectPath(context, -13, 13, 26, 15, 4);
        context.fill();
        roundedRectPath(context, -12, -36, 24, 13, 4);
        context.fill();

        context.fillStyle = '#0c0f12';
        for (const side of [-1, 1]) {
            for (const row of [-1, 1]) {
                context.fillRect(side * 25 - (side < 0 ? 10 : 0), row * 25 - 11, 10, 22);
            }
        }

        context.fillStyle = 'rgba(255,226,145,0.9)';
        context.fillRect(-15, 38, 8, 4);
        context.fillRect(7, 38, 8, 4);
        context.fillStyle = 'rgba(255,76,55,0.85)';
        context.fillRect(-15, -43, 8, 4);
        context.fillRect(7, -43, 8, 4);

        context.fillStyle = 'rgba(255,255,255,0.12)';
        context.fillRect(-4, -36, 8, 64);

        if (player.id === state.latest?.leaderId) {
            const pulse = 0.45 + Math.sin(performance.now() / 240) * 0.12;
            context.strokeStyle = `rgba(255,176,32,${pulse})`;
            context.lineWidth = 4;
            context.beginPath();
            context.arc(0, 0, 57, 0, Math.PI * 2);
            context.stroke();
        }

        context.restore();
    }

    function drawWreck(player) {
        context.save();
        context.translate(player.x, player.y);
        context.rotate(-player.angle);

        context.fillStyle = 'rgba(0,0,0,0.35)';
        roundedRectPath(context, -15, -35, 40, 82, 11);
        context.fill();

        context.fillStyle = '#3b3f42';
        roundedRectPath(context, -21, -43, 42, 86, 10);
        context.fill();

        context.strokeStyle = 'rgba(255,255,255,0.16)';
        context.lineWidth = 1.5;
        context.stroke();

        context.strokeStyle = 'rgba(235,76,45,0.6)';
        context.lineWidth = 3;
        context.beginPath();
        context.moveTo(-15, -20);
        context.lineTo(15, 20);
        context.moveTo(15, -20);
        context.lineTo(-15, 20);
        context.stroke();

        context.restore();
    }

    function drawParticles() {
        for (const particle of state.particles) {
            const alpha = clamp(particle.life / particle.maxLife, 0, 1);
            context.globalAlpha = alpha;
            context.fillStyle = particle.color;
            context.beginPath();
            context.arc(particle.x, particle.y, particle.size * (0.35 + alpha * 0.65), 0, Math.PI * 2);
            context.fill();
        }
        context.globalAlpha = 1;
    }

    function drawLabels(frame) {
        const scale = getScale();
        const leaderId = state.latest?.leaderId;

        for (const player of frame.players.values()) {
            const point = worldToScreen(player.x, player.y, scale);
            if (point.x < -140 || point.x > viewport.width + 140
                || point.y < -100 || point.y > viewport.height + 160) {
                continue;
            }

            const isMe = player.id === state.myId;
            const isLeader = player.id === leaderId;
            const label = player.alive
                ? (isMe ? 'ВЫ' : player.name)
                : `${isMe ? 'ВЫ · ' : ''}${player.name}`;

            const alpha = player.alive ? 1 : 0.58;
            context.save();
            context.globalAlpha = alpha;
            context.font = '600 12px "Segoe UI", Arial, sans-serif';
            context.textBaseline = 'middle';

            const metrics = context.measureText(label);
            const padding = 9;
            const dot = 6;
            const width = metrics.width + padding * 2 + dot + 5;
            const height = 23;
            const x = point.x - width / 2;
            const y = point.y - 58;

            roundedRectPath(context, x, y, width, height, 8);
            context.fillStyle = 'rgba(8,13,10,0.76)';
            context.fill();
            context.strokeStyle = isMe ? 'rgba(255,255,255,0.55)' : 'rgba(255,255,255,0.13)';
            context.lineWidth = 1;
            context.stroke();

            context.fillStyle = colorOf(player.color);
            context.beginPath();
            context.arc(x + padding + dot / 2, y + height / 2, dot / 2, 0, Math.PI * 2);
            context.fill();

            context.fillStyle = player.alive ? '#f3f4f2' : '#c5c7c4';
            context.fillText(label, x + padding + dot + 5, y + height / 2 + 0.5);

            if (isLeader) {
                context.font = '700 14px "Segoe UI", Arial, sans-serif';
                context.fillStyle = '#ffb020';
                context.textAlign = 'center';
                context.fillText('♛', point.x, y - 10);
            }

            context.restore();
        }
    }

    function drawScreenEffects() {
        const width = viewport.width;
        const height = viewport.height;

        const vignette = context.createRadialGradient(
            width / 2, height / 2, Math.min(width, height) * 0.16,
            width / 2, height / 2, Math.max(width, height) * 0.72
        );
        vignette.addColorStop(0, 'rgba(0,0,0,0)');
        vignette.addColorStop(0.68, 'rgba(0,0,0,0.12)');
        vignette.addColorStop(1, 'rgba(0,0,0,0.62)');
        context.fillStyle = vignette;
        context.fillRect(0, 0, width, height);

        const now = performance.now();
        if (state.damageFlashUntil > now) {
            const alpha = ((state.damageFlashUntil - now) / 320) * 0.32;
            context.fillStyle = `rgba(255,48,18,${alpha})`;
            context.fillRect(0, 0, width, height);
        }
    }

    function drawWaiting() {
        if (!state.latest) {
            context.save();
            context.font = '600 16px "Segoe UI", Arial, sans-serif';
            context.fillStyle = 'rgba(255,255,255,0.42)';
            context.textAlign = 'center';
            context.fillText('Ожидание данных трассы…', viewport.width / 2, viewport.height / 2);
            context.restore();
        }
    }

    function drawFrame(frame) {
        const width = viewport.width;
        const height = viewport.height;

        context.setTransform(viewport.dpr, 0, 0, viewport.dpr, 0, 0);
        context.fillStyle = '#0b110d';
        context.fillRect(0, 0, width, height);

        if (!frame) {
            drawWaiting();
            drawScreenEffects();
            return;
        }

        const scale = getScale();
        const shake = state.shake;
        const shakeX = shake > 0 ? (Math.random() - 0.5) * 16 * shake : 0;
        const shakeY = shake > 0 ? (Math.random() - 0.5) * 16 * shake : 0;

        context.save();
        context.translate(width / 2 + shakeX, height / 2 + shakeY);
        context.rotate(-state.cam.angle);
        context.scale(scale, -scale);
        context.translate(-state.cam.x, -state.cam.y);

        drawGround();
        drawRoad();
        drawRoadside();
        drawObstacles();
        drawCars(frame);
        drawParticles();

        context.restore();

        drawLabels(frame);
        drawScreenEffects();
    }

    // ---------------------------------------------------------------------
    // HUD и оверлеи.
    // ---------------------------------------------------------------------

    function updateSnapshotUi(snapshot, now) {
        setText(ui.roomLabel, `${snapshot.roomName} · ${snapshot.players.length}/${snapshot.capacity}`);
        setText(ui.aliveCount, `${snapshot.aliveCount} / ${snapshot.players.length}`);
        setText(ui.raceTime, formatTime(snapshot.raceTime));
        updateLivesHud(snapshot);

        if (!ui.leaderboardList || (now - state.lastLeaderboardAt < 0.12 && ui.leaderboardList.childElementCount > 0)) {
            renderPhase(snapshot);
            renderSpectator(snapshot);
            return;
        }

        state.lastLeaderboardAt = now;
        renderLeaderboard(snapshot);
        renderPhase(snapshot);
        renderSpectator(snapshot);
    }

    function updateLivesHud(snapshot) {
        if (!ui.livesValue) {
            return;
        }

        const me = snapshot?.players.find((player) => player.id === state.myId) || null;
        const maxLives = snapshot?.maxLives || 3;
        const lives = me?.lives ?? 0;

        if (!me) {
            setText(ui.livesValue, '—');
            ui.livesValue.classList.remove('danger');
        } else if (!me.alive) {
            setText(ui.livesValue, '0');
            ui.livesValue.classList.add('danger');
        } else {
            setText(ui.livesValue, '♥'.repeat(lives) + '♡'.repeat(Math.max(0, maxLives - lives)));
            ui.livesValue.classList.toggle('danger', lives <= 1);
        }
    }

    function renderLeaderboard(snapshot) {
        if (!ui.leaderboardList) {
            return;
        }

        const fragment = document.createDocumentFragment();
        const players = [...snapshot.players].sort((a, b) => a.place - b.place);

        for (const player of players) {
            const row = document.createElement('div');
            row.className = 'lb-row';
            if (player.id === state.myId) {
                row.classList.add('is-me');
            }
            if (!player.alive) {
                row.classList.add('is-dead');
            }
            if (player.id === snapshot.leaderId) {
                row.classList.add('is-leader');
            }

            const place = document.createElement('span');
            place.className = 'lb-place';
            place.textContent = String(player.place);

            const dot = document.createElement('span');
            dot.className = 'lb-dot';
            dot.style.background = colorOf(player.color);

            const name = document.createElement('span');
            name.className = 'lb-name';
            name.textContent = player.id === state.myId ? `${player.name} (вы)` : player.name;
            name.title = player.name;

            const distance = document.createElement('span');
            distance.className = 'lb-distance';
            distance.textContent = `${formatNumber(player.distance)} м`;

            const status = document.createElement('span');
            status.className = 'lb-status';
            status.textContent = player.alive ? `♥${player.lives}` : '💀';

            row.append(place, dot, name, distance, status);
            fragment.append(row);
        }

        if (players.length === 0) {
            const empty = document.createElement('div');
            empty.className = 'lb-empty';
            empty.textContent = 'Ожидание гонщиков…';
            fragment.append(empty);
        }

        ui.leaderboardList.replaceChildren(fragment);
    }

    function setPhaseBanner(visible, kicker, title, subtitle) {
        if (!ui.phaseBanner) {
            return;
        }

        ui.phaseBanner.classList.toggle('hidden', !visible);
        if (visible) {
            setText(ui.phaseKicker, kicker);
            setText(ui.phaseTitle, title);
            setText(ui.phaseSub, subtitle);
        }
    }

    function renderPhase(snapshot) {
        if (!ui.phaseBanner) {
            return;
        }

        if (snapshot.phase === 'countdown') {
            state.phaseSeen = 'countdown';
            ui.phaseBanner.dataset.mode = 'countdown';
            setPhaseBanner(
                true,
                'СТАРТ ЧЕРЕЗ',
                String(Math.max(1, Math.ceil(snapshot.timer))),
                'W — газ · S — тормоз · A / D — руль'
            );
            return;
        }

        if (snapshot.phase === 'roundover') {
            if (state.phaseSeen !== 'roundover') {
                state.phaseSeen = 'roundover';
            }

            ui.phaseBanner.dataset.mode = 'roundover';
            const title = snapshot.winnerName
                ? `${snapshot.winnerName} — победитель`
                : 'Все разбились';
            setPhaseBanner(
                true,
                'Итоги заезда',
                title,
                `Новая гонка через ${Math.max(1, Math.ceil(snapshot.timer))}…`
            );
            return;
        }

        if (state.phaseSeen !== 'racing') {
            state.phaseSeen = 'racing';
            state.raceFlashUntil = performance.now() + 1300;
        }

        ui.phaseBanner.dataset.mode = 'racing';
        if (performance.now() < state.raceFlashUntil) {
            setPhaseBanner(true, 'Погнали', 'ВПЕРЁД!', 'Выживи и обгони всех');
        } else {
            setPhaseBanner(false, '', '', '');
        }
    }

    function renderSpectator(snapshot) {
        if (!ui.spectatorBanner) {
            return;
        }

        const me = snapshot.players.find((player) => player.id === state.myId);
        if (!me || me.alive || snapshot.phase !== 'racing') {
            ui.spectatorBanner.classList.add('hidden');
            return;
        }

        const leader = snapshot.players.find((player) => player.id === snapshot.leaderId);
        const reason = me.deathReason || 'Вы разбились';
        const target = leader ? ` · Наблюдение за лидером: ${leader.name}` : ' · Свободная камера';
        setText(ui.spectatorBanner, `💀 ${reason}${target}`);
        ui.spectatorBanner.classList.remove('hidden');
    }

    function updateLiveHud(frame) {
        const me = frame && state.myId ? frame.players.get(state.myId) : null;

        if (me) {
            const speed = Math.max(0, me.speed || 0);
            const maxSpeed = state.world.maxSpeed || DEFAULT_WORLD.maxSpeed;
            setText(ui.speedValue, String(Math.round(speed * 0.12)));
            if (ui.speedFill) {
                ui.speedFill.style.width = `${clamp((speed / maxSpeed) * 100, 0, 100)}%`;
            }
            setText(ui.distanceValue, `${formatNumber(me.distance || 0)} м`);
            ui.speedPanel?.classList.toggle('is-dead', !me.alive);
        } else {
            setText(ui.speedValue, '0');
            if (ui.speedFill) {
                ui.speedFill.style.width = '0%';
            }
            setText(ui.distanceValue, '— м');
            ui.speedPanel?.classList.remove('is-dead');
        }

        updateLivesHud(state.latest);

        if (state.latest) {
            setText(ui.raceTime, formatTime(state.latest.raceTime));
        }
    }

    function setConnectionStatus(mode) {
        if (!ui.connectionStatus) {
            return;
        }

        ui.connectionStatus.dataset.state = mode;
        const labels = {
            online: 'В СЕТИ',
            connecting: 'ПОДКЛЮЧЕНИЕ',
            reconnecting: 'ПЕРЕПОДКЛЮЧЕНИЕ',
            offline: 'ОФЛАЙН'
        };
        setText(ui.connectionText, labels[mode] || mode);
    }

    function showJoinOverlay(message, options = {}) {
        if (!ui.joinOverlay) {
            return;
        }

        ui.joinOverlay.classList.remove('hidden');
        setText(ui.joinStatus, message);
        ui.joinLoader?.classList.toggle('hidden', options.loading === false);
        ui.btnRetry?.classList.toggle('hidden', !options.retry);
        ui.btnOpenRooms?.classList.toggle('hidden', !options.rooms);
    }

    function hideJoinOverlay() {
        ui.joinOverlay?.classList.add('hidden');
    }

    function setRoomError(message) {
        if (ui.roomError) {
            setText(ui.roomError, message || '');
        }
    }

    function setRoomModalBusy(busy) {
        for (const button of [ui.btnQuick, ui.btnCreate, ui.btnRefresh]) {
            if (button) {
                button.disabled = busy;
            }
        }
    }

    function openRoomModal() {
        resetInput();
        ui.roomModal?.classList.remove('hidden');
        setRoomError('');
        requestRooms();
    }

    function closeRoomModal() {
        ui.roomModal?.classList.add('hidden');
    }

    function renderRoomList() {
        if (!ui.roomList) {
            return;
        }

        const fragment = document.createDocumentFragment();
        const rooms = [...state.roomList].sort((a, b) => a.id.localeCompare(b.id, 'ru', { numeric: true }));

        for (const room of rooms) {
            const item = document.createElement('div');
            item.className = 'room-item';
            if (room.id === state.roomId) {
                item.classList.add('is-current');
            }

            const info = document.createElement('div');
            info.className = 'room-item-info';

            const name = document.createElement('div');
            name.className = 'room-item-name';
            name.textContent = room.name;

            const meta = document.createElement('div');
            meta.className = 'room-item-meta';
            const phase = room.phase === 'racing'
                ? 'гонка идёт'
                : room.phase === 'roundover'
                    ? 'итоги'
                    : 'подготовка';
            meta.textContent = `${room.players}/${room.capacity} гонщиков · ${phase}`;

            info.append(name, meta);

            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'btn-small';

            if (room.id === state.roomId) {
                button.textContent = 'Вы здесь';
                button.disabled = true;
            } else if (!room.joinable) {
                button.textContent = 'Заполнена';
                button.disabled = true;
            } else {
                button.textContent = 'Войти';
                button.addEventListener('click', () => {
                    joinRoom(room.id, { silent: true, fromModal: true });
                });
            }

            item.append(info, button);
            fragment.append(item);
        }

        if (rooms.length === 0) {
            const empty = document.createElement('div');
            empty.className = 'room-empty';
            empty.textContent = 'Пока нет активных трасс. Создайте первую.';
            fragment.append(empty);
        }

        ui.roomList.replaceChildren(fragment);
    }

    async function requestRooms() {
        const connection = state.connection;
        if (!connection || connection.state !== signalR.HubConnectionState.Connected) {
            state.roomList = [];
            renderRoomList();
            return;
        }

        try {
            const rooms = await connection.invoke('GetRooms');
            state.roomList = Array.isArray(rooms) ? rooms : [];
            renderRoomList();
        } catch (error) {
            setRoomError('Не удалось получить список трасс.');
        }
    }

    // ---------------------------------------------------------------------
    // Сеть.
    // ---------------------------------------------------------------------

    function applyJoinResult(result) {
        state.myId = result.playerId;
        state.roomId = result.roomId;
        state.roomName = result.roomName;
        state.joined = true;
        state.snapshots = [];
        state.clockOffset = null;
        state.roundNumber = null;
        state.latest = null;
        state.aliveById.clear();
        state.livesById.clear();
        state.destroyedBands = new Set();
        state.particles.length = 0;
        state.forceSnapNext = true;
        state.phaseSeen = '';
        state.cam.initialized = false;
        state.roomList = [];
        state.lastLeaderboardAt = 0;

        setText(ui.roomLabel, `${state.roomName} · 0/${result.capacity}`);
        hideJoinOverlay();
        closeRoomModal();
    }

    async function joinRoom(roomId, options = {}) {
        const connection = state.connection;
        if (!connection || connection.state !== signalR.HubConnectionState.Connected) {
            if (!options.silent) {
                showJoinOverlay('Нет соединения с сервером.', { retry: true, rooms: true, loading: false });
            }
            return null;
        }

        try {
            const result = roomId
                ? await connection.invoke('JoinRoom', roomId)
                : await connection.invoke('JoinRoom', null);

            if (!result || !result.success) {
                const message = result?.error || 'Не удалось войти на трассу.';
                if (options.fromModal) {
                    setRoomError(message);
                } else if (!options.silent) {
                    showJoinOverlay(message, { retry: true, rooms: true, loading: false });
                }
                return null;
            }

            applyJoinResult(result);
            return result;
        } catch (error) {
            const message = 'Ошибка подключения к трассе.';
            if (options.fromModal) {
                setRoomError(message);
            } else if (!options.silent) {
                showJoinOverlay(message, { retry: true, rooms: true, loading: false });
            }
            return null;
        }
    }

    async function createRoom() {
        const connection = state.connection;
        if (!connection || connection.state !== signalR.HubConnectionState.Connected) {
            setRoomError('Нет соединения с сервером.');
            return;
        }

        setRoomModalBusy(true);
        try {
            const result = await connection.invoke('CreateRoom');
            if (!result || !result.success) {
                setRoomError(result?.error || 'Не удалось создать трассу.');
                return;
            }
            applyJoinResult(result);
        } catch (error) {
            setRoomError('Не удалось создать трассу.');
        } finally {
            setRoomModalBusy(false);
        }
    }

    function sendInput() {
        const connection = state.connection;
        if (!connection || connection.state !== signalR.HubConnectionState.Connected || !state.joined) {
            return;
        }

        const steer = (state.input.right ? 1 : 0) - (state.input.left ? 1 : 0);
        connection.send('SendInput', {
            steer,
            throttle: state.input.throttle,
            brake: state.input.brake
        }).catch(() => {
            // Соединение переподключится автоматически.
        });
    }

    function resetInput() {
        state.input.left = false;
        state.input.right = false;
        state.input.throttle = false;
        state.input.brake = false;
        document.querySelectorAll('.touch-button.active').forEach((button) => button.classList.remove('active'));
        sendInput();
    }

    async function startConnection() {
        const connection = state.connection;
        if (!connection || connection.state !== signalR.HubConnectionState.Disconnected) {
            return;
        }

        setConnectionStatus('connecting');
        showJoinOverlay('Подключение к серверу…', { loading: true });

        try {
            await connection.start();
            setConnectionStatus('online');
            const result = await joinRoom(null, { silent: true });
            if (!result) {
                showJoinOverlay('Не удалось войти на трассу.', { retry: true, rooms: true, loading: false });
            }
            await requestRooms();
        } catch (error) {
            setConnectionStatus('offline');
            showJoinOverlay('Сервер недоступен. Проверьте соединение.', {
                retry: true,
                rooms: true,
                loading: false
            });
        }
    }

    function buildConnection() {
        const connection = new signalR.HubConnectionBuilder()
            .withUrl('/GameHub')
            .withAutomaticReconnect([0, 1000, 3000, 5000, 10000])
            .configureLogging(signalR.LogLevel.Warning)
            .build();

        state.connection = connection;

        connection.on('Snapshot', handleSnapshot);
        connection.on('RoomList', (rooms) => {
            state.roomList = Array.isArray(rooms) ? rooms : [];
            if (!ui.roomModal?.classList.contains('hidden')) {
                renderRoomList();
            }
        });

        connection.onreconnecting(() => {
            setConnectionStatus('reconnecting');
        });

        connection.onreconnected(async () => {
            setConnectionStatus('online');
            showJoinOverlay('Возвращение на трассу…', { loading: true });
            const result = await joinRoom(null, { silent: true });
            if (!result) {
                showJoinOverlay('Не удалось вернуться на трассу.', {
                    retry: true,
                    rooms: true,
                    loading: false
                });
            }
            await requestRooms();
        });

        connection.onclose(() => {
            setConnectionStatus('offline');
            showJoinOverlay('Соединение потеряно.', {
                retry: true,
                rooms: true,
                loading: false
            });
        });

        return connection;
    }

    // ---------------------------------------------------------------------
    // Ввод.
    // ---------------------------------------------------------------------

    const keyMap = {
        ArrowUp: 'throttle',
        KeyW: 'throttle',
        ArrowDown: 'brake',
        KeyS: 'brake',
        ArrowLeft: 'left',
        KeyA: 'left',
        ArrowRight: 'right',
        KeyD: 'right'
    };

    function setControl(control, value) {
        if (!control || state.input[control] === value) {
            return;
        }

        state.input[control] = value;
        sendInput();
    }

    window.addEventListener('keydown', (event) => {
        if (event.target instanceof HTMLElement
            && /^(INPUT|TEXTAREA|SELECT)$/.test(event.target.tagName)) {
            return;
        }

        if (event.code === 'Escape') {
            closeRoomModal();
            return;
        }

        const modalOpen = ui.roomModal && !ui.roomModal.classList.contains('hidden');
        const joinOpen = ui.joinOverlay && !ui.joinOverlay.classList.contains('hidden');
        if (modalOpen || joinOpen) {
            return;
        }

        const control = keyMap[event.code];
        if (!control) {
            return;
        }

        event.preventDefault();
        setControl(control, true);
    }, { passive: false });

    window.addEventListener('keyup', (event) => {
        const control = keyMap[event.code];
        if (!control) {
            return;
        }

        event.preventDefault();
        setControl(control, false);
    }, { passive: false });

    window.addEventListener('blur', resetInput);
    document.addEventListener('visibilitychange', () => {
        if (document.visibilityState === 'hidden') {
            resetInput();
        }
    });

    function bindTouchControls() {
        document.querySelectorAll('.touch-button').forEach((button) => {
            const control = button.dataset.control;
            const update = (value) => {
                if (!control) {
                    return;
                }
                if (state.input[control] === value) {
                    return;
                }
                state.input[control] = value;
                button.classList.toggle('active', value);
                sendInput();
            };

            button.addEventListener('pointerdown', (event) => {
                event.preventDefault();
                try {
                    button.setPointerCapture(event.pointerId);
                } catch (error) {
                    // Некоторые браузеры не поддерживают захват указателя для кнопок.
                }
                update(true);
            });

            for (const name of ['pointerup', 'pointercancel', 'lostpointercapture']) {
                button.addEventListener(name, () => update(false));
            }

            button.addEventListener('contextmenu', (event) => event.preventDefault());
        });
    }

    // ---------------------------------------------------------------------
    // Инициализация.
    // ---------------------------------------------------------------------

    function stopConnection() {
        const connection = state.connection;
        if (connection && connection.state !== signalR.HubConnectionState.Disconnected) {
            connection.stop().catch(() => {
                // Страница уже уходит; ошибка закрытия не влияет на навигацию.
            });
        }
    }

    function bindUi() {
        document.querySelectorAll('form.logout-form').forEach((form) => {
            form.addEventListener('submit', stopConnection);
        });

        ui.btnRetry?.addEventListener('click', () => {
            if (state.connection?.state === signalR.HubConnectionState.Disconnected) {
                startConnection();
            } else {
                joinRoom(state.joined ? state.roomId : null);
            }
        });

        ui.btnOpenRooms?.addEventListener('click', openRoomModal);
        ui.btnRooms?.addEventListener('click', openRoomModal);
        ui.btnCloseRooms?.addEventListener('click', closeRoomModal);
        ui.btnRefresh?.addEventListener('click', requestRooms);

        ui.btnQuick?.addEventListener('click', async () => {
            setRoomError('');
            setRoomModalBusy(true);
            const roomId = state.joined ? state.roomId : null;
            const result = await joinRoom(roomId, { silent: true, fromModal: true });
            if (!result) {
                setRoomError('Не удалось начать гонку.');
            }
            setRoomModalBusy(false);
        });

        ui.btnCreate?.addEventListener('click', createRoom);

        ui.roomModal?.addEventListener('click', (event) => {
            if (event.target === ui.roomModal) {
                closeRoomModal();
            }
        });
    }

    function frame(now) {
        const delta = Math.min(0.05, Math.max(0, (now - lastFrameAt) / 1000));
        lastFrameAt = now;

        resizeCanvas();
        const renderFrame = buildRenderFrame();
        updateCamera(delta, renderFrame);
        updateParticles(delta);
        state.shake = Math.max(0, state.shake - delta * 1.8);

        drawFrame(renderFrame);
        updateLiveHud(renderFrame);

        requestAnimationFrame(frame);
    }

    buildConnection();
    bindUi();
    bindTouchControls();
    resizeCanvas();
    requestAnimationFrame(frame);
    startConnection();

    window.addEventListener('pagehide', stopConnection);

    window.setInterval(() => {
        if (state.joined && document.visibilityState === 'visible') {
            sendInput();
        }
    }, 100);
})();
