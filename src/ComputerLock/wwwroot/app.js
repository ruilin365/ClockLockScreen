/* 交互：
   1) 开关 / 分段控件的拖动（按 prism_ui 的 pointer 拖动 + 滑块吸附）
   2) 底栏玻璃镜片（照 prism_ui/lib/navigation_dock.dart 的 FloatingNavigationBar 移植）：
      - 按下：镜片弹起变大、底栏轻微膨胀，镜片弹到按下的目标
      - 拖动：镜片带跟随弹簧跟手，越过两端有橡皮筋阻尼（_overdrag = 0.35）
      - 拖过头：根据镜片速度和加速度挤压/拉伸（jelly：宽 (1+stretch)，高 (1-1.4*stretch)）
      - 松手：travelSpring 带一点回弹吸附到最近项，到位后镜片落下恢复原大小
   所有监听挂在 document 上做事件委托，Blazor 重新渲染局部 DOM 后依然有效。 */
(function () {
    if (window.__clockLockUiDrag) {
        return;
    }
    window.__clockLockUiDrag = true;

    /* 拖动结束后浏览器还会补发一个原生 click，用它把那次 click 吞掉；
       armSwallow 带超时兜底，永远不会留下“下一点击被吃掉”的残留状态。
       程序触发的 el.click() 不是 isTrusted，永远放行。 */
    var swallowNativeClick = false;
    var swallowTimer = 0;

    function armSwallow() {
        swallowNativeClick = true;
        clearTimeout(swallowTimer);
        swallowTimer = setTimeout(function () {
            swallowNativeClick = false;
        }, 150);
    }

    function tap(el) {
        if (!el) {
            return;
        }
        setTimeout(function () {
            swallowNativeClick = false;
            clearTimeout(swallowTimer);
            el.click();
        }, 0);
    }

    document.addEventListener('click', function (e) {
        if (!swallowNativeClick || !e.isTrusted) {
            return;
        }
        swallowNativeClick = false;
        clearTimeout(swallowTimer);
        e.preventDefault();
        e.stopImmediatePropagation();
    }, true);

    /* 桌面应用里不需要任何 HTML5 原生拖拽（防止拖出 a[href] 的幽灵链接） */
    document.addEventListener('dragstart', function (e) {
        e.preventDefault();
    }, true);

    function clamp(v, min, max) {
        return Math.max(min, Math.min(max, v));
    }

    function indexOfActive(list) {
        for (var i = 0; i < list.length; i++) {
            if (list[i].classList.contains('active') || list[i].classList.contains('nav-active')) {
                return i;
            }
        }
        return 0;
    }


    function isDarkUi() {
        var root = document.querySelector('.app-root');
        return !!(root && root.classList.contains('dark-mode'));
    }

    function smoothstep(a, b, x) {
        if (a === b) {
            return x < a ? 0 : 1;
        }
        var t = clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /* ============================================================
       弹簧（对应 Flutter SpringDescription）
       ============================================================ */
    function springCfg(stiffness, ratio, mass) {
        mass = mass || 1;
        return {
            stiffness: stiffness,
            damping: 2 * ratio * Math.sqrt(stiffness * mass),
            mass: mass
        };
    }

    // 时长 400ms、bounce 0.15（dampingRatio = 1 - bounce = 0.85）
    var TRAVEL_SPRING = springCfg(247, 0.85);
    // FlClash _followSpring: stiffness 1024, ratio 0.9
    var FOLLOW_SPRING = springCfg(1024, 0.9);
    // FlClash _liftSpring: duration 250ms
    var LIFT_SPRING = springCfg(631, 0.9);
    // FlClash _jellySpring: stiffness 100, ratio 0.4
    var JELLY_SPRING = springCfg(100, 0.4);
    // FlClash _pressSpring: stiffness 311, ratio 0.593
    var PRESS_SPRING = springCfg(311, 0.593);
    // FlClash _trackSpring: duration 120ms
    var TRACK_SPRING = springCfg(2741, 1);

    function makeSpring(value, cfg) {
        return {
            value: value,
            target: value,
            velocity: 0,
            stiffness: cfg.stiffness,
            damping: cfg.damping,
            mass: cfg.mass
        };
    }

    function springTo(s, target, cfg) {
        s.target = target;
        if (cfg) {
            s.stiffness = cfg.stiffness;
            s.damping = cfg.damping;
            s.mass = cfg.mass;
        }
    }

    // 返回本步结束时加速度（jelly 需要用它算“刹车挤压”）
    function stepSpring(s, dt) {
        var sub = Math.max(1, Math.ceil(dt / (1 / 240)));
        var h = dt / sub;
        var accel = 0;
        for (var i = 0; i < sub; i++) {
            accel = (-s.stiffness * (s.value - s.target) - s.damping * s.velocity) / s.mass;
            s.velocity += accel * h;
            s.value += s.velocity * h;
        }
        return accel;
    }

    function springActive(s) {
        return Math.abs(s.velocity) > 0.0004 || Math.abs(s.value - s.target) > 0.0004;
    }

    /* ============================================================
       底栏玻璃镜片（移植自 prism_ui/lib/navigation_dock.dart）
       ============================================================ */
    var DOCK_OVERDRAG = 0.35;        // _overdrag：拖过两端时的橡皮筋上限（单位：项）
    var DOCK_LENS_LIFT_W = 19;       // 按下/拖动时镜片比单个按钮加宽的总量（左右各 9.5）
    var DOCK_LENS_LIFT_H = 19;       // 按下/拖动时镜片超出底栏上下的总量（上下各 9.5）
    var DOCK_JELLY_ASPECT = 1.4;     // _jellyAspect

    var dockState = null;

    // _rubberBand：越界越难拖，最多到 limit
    function rubberBand(overshoot, limit) {
        var abs = Math.abs(overshoot);
        var sign = overshoot < 0 ? -1 : 1;
        var pull = 1 - 1 / (abs * 0.55 / limit + 1);
        return limit * pull * sign;
    }

    function measureDock(d) {
        if (!d.items.length) {
            return;
        }
        var first = d.items[0];
        d.itemW = first.offsetWidth || 90;
        d.itemH = first.offsetHeight || 56;
        d.padLeft = first.offsetLeft;
        d.padTop = first.offsetTop;
        d.dockW = d.box.offsetWidth || 370;
        d.dockH = d.box.offsetHeight || 66;
    }

    function dockPosAt(d, clientX) {
        var rect = d.box.getBoundingClientRect();
        var scaleX = d.scaleX || 1;
        var localX = (clientX - rect.left) / scaleX - d.padLeft;
        var raw = localX / d.itemW - 0.5;
        var last = d.items.length - 1;
        if (raw < 0) {
            return rubberBand(raw, DOCK_OVERDRAG);
        }
        if (raw > last) {
            return last + rubberBand(raw - last, DOCK_OVERDRAG);
        }
        return raw;
    }

    function dockLensRect(d) {
        var lift = clamp(d.lift.value, 0, 1);
        var stretch = d.jelly.value;
        // 静息：镜片正好填满单个按钮格 → 左边 / 右边留空都等于上下留空（底栏 padding）
        var baseW = d.itemW + DOCK_LENS_LIFT_W * lift;
        var dockOverflow = Math.max(0, d.dockH - d.itemH) + DOCK_LENS_LIFT_H;
        var baseH = d.itemH + dockOverflow * lift;
        // 拖动时整体放大并弹到底栏外面（不再夹在底栏范围内），速度越快越拉宽压扁
        var w = Math.max(8, baseW * (1 + stretch));
        var h = Math.max(8, baseH * (1 - stretch * DOCK_JELLY_ASPECT));
        var center = (d.lensSpring.value + 0.5) * d.itemW;
        var x = d.padLeft + center - w / 2;
        var y = d.padTop + (d.itemH - h) / 2;
        return { x: x, y: y, w: w, h: h };
    }

    function applyDockFrame(d) {
        var r = dockLensRect(d);
        d.lens.style.width = r.w.toFixed(2) + 'px';
        d.lens.style.height = r.h.toFixed(2) + 'px';
        d.lens.style.transform = 'translate3d(' + r.x.toFixed(2) + 'px,' + r.y.toFixed(2) + 'px,0)';

        var lift = clamp(d.lift.value, 0, 1);
        var lifting = lift > 0.02;
        d.box.classList.toggle('lens-lifted', lifting);

        // 按下时整条底栏膨胀（_RenderPressTransform：swell）+ 拖出边界时的横向拉伸（_pullStretch = 0.5）
        var swell = 1 + d.swell.value * Math.min(1 / 8, 16 / Math.max(1, d.dockW));
        var sx = swell * (1 + Math.abs(d.barPull.value) / Math.max(1, d.dockW) * 0.5);
        d.scaleX = sx;
        d.scaleY = swell;
        d.box.style.setProperty('--dock-sx', sx.toFixed(4));
        d.box.style.setProperty('--dock-sy', swell.toFixed(4));

        // 镜片范围内的图标/文字跟着放大（_lensMagnify = 0.16）
        var lensCenter = (d.lensSpring.value + 0.5) * d.itemW;
        for (var i = 0; i < d.items.length; i++) {
            var ic = (i + 0.5) * d.itemW;
            var closeness = clamp(1 - Math.abs(ic - lensCenter) / (d.itemW * 0.75), 0, 1);
            var scale = 1 + 0.16 * lift * closeness;
            d.items[i].style.setProperty('--item-scale', scale.toFixed(3));
        }

    }

    function dockNeedsFrames(d) {
        return d.pointerId !== null ||
            springActive(d.lensSpring) ||
            springActive(d.lift) ||
            springActive(d.jelly) ||
            springActive(d.swell) ||
            springActive(d.barPull);
    }

    function stepDock(d, dt) {
        var accel = stepSpring(d.lensSpring, dt);

        // _dropLift：等镜片升到位并且弹到目标附近，镜片才落下
        if (d.dropping && d.pointerId === null &&
            d.lift.value >= 0.975 &&
            Math.abs(d.lensSpring.target - d.lensSpring.value) <= 0.04) {
            d.dropping = false;
            springTo(d.lift, 0, LIFT_SPRING);
        }
        stepSpring(d.lift, dt);

        // _wobble：速度越快拉得越长，刹车越猛压得越扁
        var v = d.lensSpring.velocity;
        var braking = Math.max(0, -accel * (v < 0 ? -1 : 1));
        var jellyTarget = 0.2 * Math.tanh(Math.abs(v) / 3) - 0.15 * Math.tanh(braking / 25);
        if (Math.abs(jellyTarget - d.jelly.target) > 0.0004) {
            d.jelly.target = jellyTarget;
        }
        stepSpring(d.jelly, dt);
        stepSpring(d.swell, dt);
        stepSpring(d.barPull, dt);

        applyDockFrame(d);
    }

    function startDockLoop(d) {
        if (d.raf) {
            return;
        }
        d.lastFrame = performance.now();
        function tick(now) {
            if (dockState !== d) {
                d.raf = 0;
                return;
            }
            var dt = clamp((now - d.lastFrame) / 1000, 0.001, 0.05);
            d.lastFrame = now;
            stepDock(d, dt);
            if (dockNeedsFrames(d)) {
                d.raf = requestAnimationFrame(tick);
            } else {
                d.raf = 0;
                applyDockFrame(d);
            }
        }
        d.raf = requestAnimationFrame(tick);
    }

    function ensureDock() {
        var dockBox = document.querySelector('.app-dock');
        if (!dockBox) {
            dockState = null;
            return null;
        }
        var lens = dockBox.querySelector('.dock-indicator');
        var items = Array.prototype.slice.call(dockBox.querySelectorAll(':scope > .nav-item'));
        if (!lens || !items.length) {
            dockState = null;
            return null;
        }
        if (dockState && dockState.box === dockBox && dockState.lens === lens && dockState.items.length === items.length) {
            return dockState;
        }
        var active = indexOfActive(items);
        dockState = {
            box: dockBox,
            lens: lens,
            items: items,
            activeIdx: active,
            lensSpring: makeSpring(active, TRAVEL_SPRING),
            lift: makeSpring(0, LIFT_SPRING),
            jelly: makeSpring(0, JELLY_SPRING),
            swell: makeSpring(0, PRESS_SPRING),
            barPull: makeSpring(0, TRACK_SPRING),
            pointerId: null,
            pressedIdx: null,
            dragging: false,
            dropping: false,
            pressX: 0,
            lastX: 0,
            lastT: 0,
            pointerVx: 0,
            raf: 0,
            lastFrame: 0,
            itemW: 90,
            itemH: 56,
            padLeft: 5,
            padTop: 5,
            dockW: 370,
            dockH: 66,
            scaleX: 1,
            scaleY: 1
        };
        measureDock(dockState);
        applyDockFrame(dockState);

        // Blazor 路由切换 / 外部跳转后，镜片跟着新的选中项走
        var state = dockState;
        var mo = new MutationObserver(function () {
            if (dockState !== state || state.pointerId !== null) {
                return;
            }
            var idx = indexOfActive(state.items);
            if (idx !== state.activeIdx) {
                state.activeIdx = idx;
                springTo(state.lensSpring, idx, TRAVEL_SPRING);
                startDockLoop(state);
            }
        });
        mo.observe(dockBox, { subtree: true, attributes: true, attributeFilter: ['class'] });
        state.mo = mo;
        return dockState;
    }

    function scheduleEnsureDock() {
        if (scheduleEnsureDock._scheduled) {
            return;
        }
        scheduleEnsureDock._scheduled = true;
        requestAnimationFrame(function () {
            scheduleEnsureDock._scheduled = false;
            var d = ensureDock();
            if (d) {
                measureDock(d);
                startDockLoop(d);
            }
        });
    }

    /* ============================================================
       拖动状态
       ============================================================ */
    var sw = null;
    var seg = null;

    document.addEventListener('pointerdown', function (e) {
        if (e.button !== undefined && e.button !== 0) {
            return;
        }
        // 新手势开始，清掉上一轮可能残留的吞点击状态
        swallowNativeClick = false;
        clearTimeout(swallowTimer);

        var target = e.target;
        if (!target || !target.closest) {
            return;
        }

        // 开关
        var swBtn = target.closest('.win-switch');
        if (swBtn && !swBtn.disabled && !sw) {
            sw = {
                el: swBtn,
                pointerId: e.pointerId,
                startX: e.clientX,
                startOn: swBtn.classList.contains('win-switch-on'),
                moved: false,
                progress: swBtn.classList.contains('win-switch-on') ? 1 : 0
            };
            return;
        }

        // 分段控件
        var segBox = target.closest('.segmented');
        if (segBox && !seg) {
            var segs = Array.prototype.slice.call(segBox.querySelectorAll(':scope > .segment'));
            var thumb = segBox.querySelector(':scope > .segmented-indicator');
            if (!segs.length || !thumb) {
                return;
            }
            var segRect = segBox.getBoundingClientRect();
            seg = {
                box: segBox,
                segs: segs,
                thumb: thumb,
                pointerId: e.pointerId,
                startX: e.clientX,
                activeIdx: indexOfActive(segs),
                itemW: (segRect.width - 8) / segs.length,
                left: segRect.left + 4,
                moved: false,
                indexFloat: 0
            };
            seg.indexFloat = seg.activeIdx;
            return;
        }

        // 底栏镜片（按下即弹起，并弹到按下的目标项）
        var dockBox = target.closest('.app-dock');
        if (dockBox) {
            var d = ensureDock();
            if (!d || d.pointerId !== null) {
                return;
            }
            measureDock(d);
            var pressed = clamp(Math.round(dockPosAt(d, e.clientX)), 0, d.items.length - 1);
            d.pointerId = e.pointerId;
            d.pressedIdx = pressed;
            d.pressX = e.clientX;
            d.lastX = e.clientX;
            d.lastT = performance.now();
            d.pointerVx = 0;
            d.dragging = false;
            d.dropping = false;
            springTo(d.lift, 1, LIFT_SPRING);
            springTo(d.lensSpring, pressed, TRAVEL_SPRING);
            springTo(d.swell, 1, PRESS_SPRING);
            startDockLoop(d);
        }
    }, { passive: true });

    document.addEventListener('pointermove', function (e) {
        // 开关
        if (sw && e.pointerId === sw.pointerId) {
            var dx = e.clientX - sw.startX;
            if (!sw.moved && Math.abs(dx) > 4) {
                sw.moved = true;
                sw.el.classList.add('dragging');
                sw.rect = sw.el.getBoundingClientRect();
            }
            if (sw.moved) {
                e.preventDefault();
                var pad = 4, thumb = 24;
                var usable = sw.rect.width - pad * 2 - thumb;
                var p = clamp((e.clientX - sw.rect.left - pad - thumb / 2) / usable, 0, 1);
                sw.progress = p;
                sw.el.style.setProperty('--drag-x', (pad + thumb / 2 + p * usable) + 'px');
                // 照 switch.dart：_toggle 随拖动进度实时变化，槽色 Color.lerp(track, primary, progress)
                sw.el.style.setProperty('--sw-on', p.toFixed(3));
            }
            return;
        }

        // 分段控件
        if (seg && e.pointerId === seg.pointerId) {
            var sdx = e.clientX - seg.startX;
            if (!seg.moved && Math.abs(sdx) > 4) {
                seg.moved = true;
                seg.box.classList.add('dragging');
                seg.thumb.style.transition = 'none';
            }
            if (seg.moved) {
                e.preventDefault();
                var maxIdx = seg.segs.length - 1;
                var f = clamp((e.clientX - seg.left) / seg.itemW - 0.5, 0, maxIdx);
                seg.indexFloat = f;
                seg.thumb.style.transform = 'translateX(' + (f * seg.itemW) + 'px)';
            }
            return;
        }

        // 底栏镜片：越过滑移阈值后跟手（_followSpring），并带越界阻尼
        var d = dockState;
        if (d && d.pointerId === e.pointerId) {
            var now = performance.now();
            var tdx = now - d.lastT;
            if (tdx > 0) {
                d.pointerVx = (e.clientX - d.lastX) / tdx * 1000;
                d.lastX = e.clientX;
                d.lastT = now;
            }
            if (!d.dragging && Math.abs(e.clientX - d.pressX) > 5) {
                d.dragging = true;
                d.box.classList.add('dragging');
            }
            if (d.dragging) {
                e.preventDefault();
                var pos = dockPosAt(d, e.clientX);
                springTo(d.lensSpring, pos, FOLLOW_SPRING);
                d.pressedIdx = clamp(Math.round(clamp(pos, 0, d.items.length - 1)), 0, d.items.length - 1);

                // 指针拖出底栏外框时，底栏本身被横向拉长（_pullStretch）
                var rect = d.box.getBoundingClientRect();
                var overshootPx = e.clientX - clamp(e.clientX, rect.left, rect.right);
                var limit = Math.min(rect.width, rect.height) * 7 / 32;
                springTo(d.barPull, rubberBand(overshootPx, limit), TRACK_SPRING);
                startDockLoop(d);
            }
        }
    }, { passive: false });

    function finishDrag(e) {
        // 开关
        if (sw && (!e || e.pointerId === sw.pointerId)) {
            var cur = sw;
            sw = null;
            cur.el.classList.remove('dragging');
            cur.el.style.removeProperty('--drag-x');
            cur.el.style.removeProperty('--sw-on');
            if (cur.moved) {
                armSwallow();
                var wantOn = cur.progress >= 0.5;
                if (wantOn !== cur.startOn) {
                    tap(cur.el);
                }
            }
        }

        // 分段控件
        if (seg && (!e || e.pointerId === seg.pointerId)) {
            var s = seg;
            seg = null;
            s.box.classList.remove('dragging');
            s.thumb.style.transition = '';
            if (s.moved) {
                armSwallow();
                var segNearest = clamp(Math.round(s.indexFloat), 0, s.segs.length - 1);
                if (segNearest !== s.activeIdx) {
                    s.thumb.style.transform = 'translateX(' + (segNearest * s.itemW) + 'px)';
                    tap(s.segs[segNearest]);
                } else {
                    s.thumb.style.transform = '';
                }
            }
        }

        // 底栏镜片
        var d = dockState;
        if (!d || d.pointerId === null) {
            return;
        }
        if (e && e.pointerId !== d.pointerId) {
            return;
        }
        var wasDrag = d.dragging;
        var cancelled = e && e.type === 'pointercancel';
        d.pointerId = null;
        d.dragging = false;
        d.box.classList.remove('dragging');
        springTo(d.swell, 0, PRESS_SPRING);
        springTo(d.barPull, 0, TRACK_SPRING);

        var last = d.items.length - 1;
        var idx;
        if (cancelled) {
            idx = d.activeIdx;
        } else if (wasDrag) {
            // _fling：甩一下最多越过手指下一项，按 100ms 投影速度
            var lead = d.pointerVx / d.itemW * 0.1;
            var from = d.pressedIdx === null ? d.activeIdx : d.pressedIdx;
            idx = clamp(Math.round(d.lensSpring.target + lead), Math.max(0, from - 1), Math.min(last, from + 1));
            idx = clamp(idx, 0, last);
        } else {
            idx = d.pressedIdx === null ? d.activeIdx : d.pressedIdx;
        }
        d.pressedIdx = null;
        d.dropping = true;
        springTo(d.lensSpring, idx, TRAVEL_SPRING);
        startDockLoop(d);

        if (wasDrag && !cancelled) {
            armSwallow();
            if (idx !== d.activeIdx) {
                d.activeIdx = idx;
                tap(d.items[idx]);
            }
        }
    }

    document.addEventListener('pointerup', finishDrag);
    document.addEventListener('pointercancel', finishDrag);

    /* Blazor 首次渲染 / 切换导航栏样式（侧边栏 <-> 悬浮底栏）后重新接管底栏 */
    if (document.documentElement) {
        new MutationObserver(scheduleEnsureDock).observe(document.documentElement, {
            childList: true,
            subtree: true
        });
    }
    window.addEventListener('resize', scheduleEnsureDock);
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', scheduleEnsureDock);
    } else {
        scheduleEnsureDock();
    }
    // 纹理（宿主截图）更新后重画一次
    window.__dockGlassRepaint = function () {
        if (dockState) {
            try {
                applyDockFrame(dockState);
            } catch (err) { /* ignore */ }
        }
    };
    setTimeout(scheduleEnsureDock, 150);
    setTimeout(scheduleEnsureDock, 700);
})();
