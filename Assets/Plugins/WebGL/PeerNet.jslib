// Pont WebRTC (PeerJS) pour le multijoueur navigateur.
// Topologie en étoile : l'hôte relaie les messages d'état ("S|...") directement en JS,
// pour que le relais continue même si la boucle Unity de l'hôte ralentit.
// Les positions (S, EN) passent par un second canal non fiable et non ordonné : un paquet perdu est
// remplacé par le suivant au lieu de bloquer tous les autres le temps d'être renvoyé.
var PeerNetLib = {
  $PN: {
    peer: null,
    conns: {},
    fast: {},
    isHost: false,
    obj: 'NetworkManager',

    emit: function (method, arg) {
      SendMessage(PN.obj, method, arg);
    },

    reset: function () {
      for (var k in PN.conns) { try { PN.conns[k].close(); } catch (e) {} }
      PN.conns = {};
      PN.fast = {};
      if (PN.peer) { try { PN.peer.destroy(); } catch (e) {} }
      PN.peer = null;
      PN.isHost = false;
    },

    createPeer: function (id) {
      if (typeof Peer === 'undefined') {
        PN.emit('OnNetError', 'peerjs-missing');
        return null;
      }
      var peer = id ? new Peer(id, { debug: 1 }) : new Peer({ debug: 1 });
      // V0.8.1 : un pair abandonné (hôte parti, en cours de fermeture) ne parle plus au jeu.
      peer.on('open', function (myId) { if (PN.peer === peer) PN.emit('OnNetOpen', myId); });
      peer.on('error', function (err) { if (PN.peer === peer) PN.emit('OnNetError', String(err.type || err)); });
      peer.on('disconnected', function () {
        // Perte du serveur de signalisation : les connexions existantes restent, on tente de se reconnecter.
        if (PN.peer === peer && !peer.destroyed) { try { peer.reconnect(); } catch (e) {} }
      });
      return peer;
    },

    // Reçu d'un pair (canal fiable ou rapide) ; l'hôte relaie aussitôt les états des joueurs aux autres.
    receive: function (from, data) {
      if (typeof data !== 'string') return;
      // Seulement l'état du joueur qui l'envoie ("S|<son id>|...") : un client ne peut pas déplacer l'avatar d'un autre.
      if (PN.isHost && data.lastIndexOf('S|' + from + '|', 0) === 0) {
        for (var k in PN.conns) {
          if (k !== from) PN.sendFast(k, data);
        }
      }
      PN.emit('OnNetData', from + '\n' + data);
    },

    // Canal négocié des deux côtés avec le même identifiant : aucune signalisation supplémentaire.
    openFast: function (conn) {
      var pc = conn.peerConnection;
      if (!pc) return;
      try {
        var ch = pc.createDataChannel('fast', { negotiated: true, id: 100, ordered: false, maxRetransmits: 0 });
        ch.onopen = function () { if (PN.conns[conn.peer] === conn) PN.fast[conn.peer] = ch; };
        ch.onclose = function () { if (PN.fast[conn.peer] === ch) delete PN.fast[conn.peer]; };
        ch.onmessage = function (e) { if (PN.conns[conn.peer] === conn) PN.receive(conn.peer, e.data); };
      } catch (e) {
        console.warn('PeerNet fast channel unavailable', e);
      }
    },

    // V0.7.33 : au-delà de ce volume en attente d'envoi, un message rapide est jeté plutôt qu'empilé : le suivant le
    // remplace. Sans cette limite, une connexion montante saturée allonge la file, et le retard des autres joueurs ne
    // cesse de croître.
    fastBacklog: 16384,

    // Envoi non fiable si le canal rapide est ouvert, sinon par la connexion fiable.
    sendFast: function (to, msg) {
      var ch = PN.fast[to];
      if (ch && ch.readyState === 'open') {
        if (ch.bufferedAmount > PN.fastBacklog) return;
        try { ch.send(msg); return; } catch (e) {}
      }
      var c = PN.conns[to];
      if (!c || !c.open) return;
      if (c.dataChannel && c.dataChannel.bufferedAmount > PN.fastBacklog) return;
      c.send(msg);
    },

    setup: function (conn) {
      conn.on('open', function () {
        PN.conns[conn.peer] = conn;
        PN.openFast(conn);
        PN.emit('OnPeerConnected', conn.peer);
      });
      conn.on('data', function (data) { if (PN.conns[conn.peer] === conn) PN.receive(conn.peer, data); });
      conn.on('close', function () {
        if (PN.conns[conn.peer] === conn) {
          delete PN.conns[conn.peer];
          delete PN.fast[conn.peer];
          PN.emit('OnPeerDisconnected', conn.peer);
        }
      });
      conn.on('error', function (err) { console.warn('PeerNet connection error', err); });
    },

    // V0.8.3 (16.4) : contexte audio du chat vocal, relancé au premier geste du joueur (les navigateurs le suspendent sinon).
    voiceContext: function () {
      if (PN.voiceCtx) return PN.voiceCtx;
      var C = window.AudioContext || window.webkitAudioContext;
      PN.voiceCtx = new C();
      var resume = function () { if (PN.voiceCtx.state === 'suspended') PN.voiceCtx.resume(); };
      window.addEventListener('pointerdown', resume);
      window.addEventListener('keydown', resume);
      resume();
      return PN.voiceCtx;
    },

    // G.711 µ-law.
    muEncode: function (x) {
      var pcm = Math.max(-32768, Math.min(32767, Math.round(x * 32767)));
      var sign = (pcm >> 8) & 0x80;
      if (sign) pcm = -pcm;
      if (pcm > 32635) pcm = 32635;
      pcm += 0x84;
      var exp = 7;
      for (var mask = 0x4000; (pcm & mask) === 0 && exp > 0; mask >>= 1) exp--;
      var man = (pcm >> (exp + 3)) & 0x0F;
      return (~(sign | (exp << 4) | man)) & 0xFF;
    },

    // Lecture de la ligne à retard d'une voix ('delay' échantillons en arrière, interpolée).
    voiceTap: function (sh, delay) {
      var at = sh.w - delay;
      if (at < 0) at += 2048;
      var i = Math.floor(at), f = at - i;
      return sh.buf[i & 2047] * (1 - f) + sh.buf[(i + 1) & 2047] * f;
    },

    muDecode: function (b) {
      var u = ~b & 0xFF;
      var sign = u & 0x80, exp = (u >> 4) & 0x07, man = u & 0x0F;
      var s = (((man << 3) + 0x84) << exp) - 0x84;
      return (sign ? -s : s) / 32768;
    },

    // V0.8.1 : l'hôte quitte : HQ à chaque client (ils reviennent au lobby).
    sendQuit: function (conns) {
      for (var k in conns) { try { if (conns[k].open) conns[k].send('HQ'); } catch (e) {} }
    }
  },

  PeerNet_Host: function (idPtr) {
    var id = UTF8ToString(idPtr);
    PN.reset();
    PN.isHost = true;
    var peer = PN.createPeer(id);
    if (!peer) return;
    PN.peer = peer;
    peer.on('connection', function (conn) { PN.setup(conn); });
    // V0.7.30 : onglet de l'hôte fermé ou rechargé : les clients sont prévenus aussitôt (ils reviennent au lobby).
    if (!PN.unloadHooked) {
      PN.unloadHooked = true;
      // V0.8.1 : les canaux sont fermés sans détruire la connexion : un canal qui se ferme envoie d'abord ses messages en attente
      // (HQ). Détruire la connexion aussitôt (comme avant) pouvait perdre HQ. La page, en se fermant, coupe le reste ; à défaut de
      // HQ, les clients voient le canal se fermer et reviennent au lobby tout de même.
      window.addEventListener('pagehide', function () {
        if (!PN.isHost) return;
        PN.sendQuit(PN.conns);
        for (var k in PN.conns) { try { if (PN.conns[k].dataChannel) PN.conns[k].dataChannel.close(); } catch (e) {} }
      });
    }
  },

  PeerNet_Join: function (hostIdPtr) {
    var hostId = UTF8ToString(hostIdPtr);
    PN.reset();
    var peer = PN.createPeer(null);
    if (!peer) return;
    PN.peer = peer;
    peer.on('open', function () {
      var conn = peer.connect(hostId, { reliable: true, serialization: 'json' });
      PN.setup(conn);
    });
  },

  PeerNet_Send: function (toPtr, msgPtr) {
    var c = PN.conns[UTF8ToString(toPtr)];
    if (c && c.open) c.send(UTF8ToString(msgPtr));
  },

  PeerNet_SendFast: function (toPtr, msgPtr) {
    PN.sendFast(UTF8ToString(toPtr), UTF8ToString(msgPtr));
  },

  PeerNet_BroadcastFast: function (msgPtr) {
    var msg = UTF8ToString(msgPtr);
    for (var k in PN.conns) PN.sendFast(k, msg);
  },

  PeerNet_Broadcast: function (msgPtr) {
    var msg = UTF8ToString(msgPtr);
    for (var k in PN.conns) { if (PN.conns[k].open) PN.conns[k].send(msg); }
  },

  PeerNet_Leave: function () {
    PN.reset();
  },

  // V0.8.1 : bouton "Quitter la partie" de l'hôte : HQ à chaque client, puis connexions fermées un peu plus tard pour laisser partir
  // le message (avant, elles étaient détruites aussitôt et HQ se perdait). Le jeu, lui, est aussitôt libre (nouvelle partie possible).
  PeerNet_HostQuit: function () {
    var conns = PN.conns, peer = PN.peer;
    PN.sendQuit(conns);
    PN.conns = {};
    PN.fast = {};
    PN.peer = null;
    PN.isHost = false;
    setTimeout(function () {
      for (var k in conns) { try { conns[k].close(); } catch (e) {} }
      if (peer) { try { peer.destroy(); } catch (e) {} }
    }, 500);
  },

  PeerNet_Kick: function (idPtr) {
    var id = UTF8ToString(idPtr);
    var c = PN.conns[id];
    if (!c) return;
    // On retire la connexion tout de suite (pas de second OnPeerDisconnected) et on la ferme
    // après un court délai pour laisser partir le message d'expulsion.
    delete PN.conns[id];
    delete PN.fast[id];
    setTimeout(function () { try { c.close(); } catch (e) {} }, 400);
  },

  // Résolution du jeu : à 100 %, la densité de pixels du navigateur (qu'elle change ou non en cours de partie).
  PeerNet_SetRenderScale: function (scale) {
    Module.devicePixelRatio = scale >= 1 ? undefined : (window.devicePixelRatio || 1) * scale;
  },

  PeerNet_IsPointerLocked: function () {
    return document.pointerLockElement ? 1 : 0;
  },

  PeerNet_TimezoneOffset: function () {
    return new Date().getTimezoneOffset();
  },

  // ---------- V0.8.3 (16.4) : chat vocal de proximité ----------
  // Micro capté (getUserMedia), ramené à 8 kHz, codé en G.711 µ-law par paquets de 60 ms (480 octets), envoyé au jeu en base64 avec
  // son volume (VoiceChat.OnCaptured). Lecture : un GainNode par joueur (volume réglé par le jeu), paquets enchaînés avec 120 ms
  // d'avance.
  PeerNet_VoiceStart: function () {
    var V = PN.voice || (PN.voice = { players: {} });
    V.wanted = true;
    if (V.stream || V.pending) return;
    if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) { console.warn('Chat vocal : micro indisponible'); return; }
    var ctx = PN.voiceContext();
    V.pending = true;
    navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: true } }).then(function (stream) {
      V.pending = false;
      if (!V.wanted) { stream.getTracks().forEach(function (t) { t.stop(); }); return; }
      V.stream = stream;
      var src = ctx.createMediaStreamSource(stream);
      var proc = ctx.createScriptProcessor(4096, 1, 1);
      var mute = ctx.createGain();
      mute.gain.value = 0;
      var step = 8000 / ctx.sampleRate, phase = 0, acc = 0, n = 0;
      var chunk = new Uint8Array(480), count = 0, sum = 0;
      proc.onaudioprocess = function (e) {
        var input = e.inputBuffer.getChannelData(0);
        for (var i = 0; i < input.length; i++) {
          acc += input[i]; n++;
          phase += step;
          if (phase < 1) continue;
          phase -= 1;
          var v = acc / n; acc = 0; n = 0;
          sum += v * v;
          chunk[count++] = PN.muEncode(v);
          if (count < chunk.length) continue;
          var bin = '';
          for (var k = 0; k < chunk.length; k++) bin += String.fromCharCode(chunk[k]);
          PN.emit('OnVoiceChunk', Math.sqrt(sum / chunk.length).toFixed(4) + '\n' + btoa(bin));
          count = 0; sum = 0;
        }
      };
      src.connect(proc);
      proc.connect(mute);
      mute.connect(ctx.destination);
      V.nodes = [src, proc, mute];
    }).catch(function (err) {
      V.pending = false;
      console.warn('Chat vocal : micro refusé', err);
    });
  },

  PeerNet_VoiceStop: function () {
    var V = PN.voice;
    if (!V) return;
    V.wanted = false;
    if (V.nodes) { V.nodes.forEach(function (nd) { try { nd.disconnect(); } catch (e) {} }); V.nodes = null; }
    if (V.stream) { V.stream.getTracks().forEach(function (t) { t.stop(); }); V.stream = null; }
    for (var id in V.players) { try { V.players[id].gain.disconnect(); } catch (e) {} }
    V.players = {};
  },

  PeerNet_VoicePlay: function (idPtr, dataPtr) {
    var V = PN.voice || (PN.voice = { players: {} });
    var id = UTF8ToString(idPtr), bin;
    try { bin = atob(UTF8ToString(dataPtr)); } catch (e) { return; }
    var ctx = PN.voiceContext();
    var p = V.players[id];
    if (!p) {
      var g = ctx.createGain();
      g.gain.value = 0;
      g.connect(ctx.destination);
      p = V.players[id] = { gain: g, next: 0, shift: { buf: new Float32Array(2048), w: 0, ph: 0 } };
    }
    var buf = ctx.createBuffer(1, bin.length, 8000);
    var data = buf.getChannelData(0);
    // GDD 3.7 (V0.9.2, effet 6) : voix plus graves sous 20 de sérénité (même calcul que VoicePitchShift, VoiceChat.cs).
    var ratio = V.pitch || 1, sh = p.shift, W = 800;
    for (var i = 0; i < bin.length; i++) {
      var x = PN.muDecode(bin.charCodeAt(i)), y = x;
      sh.buf[sh.w] = x;
      if (ratio < 0.999) {
        sh.ph += 1 - ratio;
        if (sh.ph >= W) sh.ph -= W;
        var other = sh.ph + W * 0.5;
        if (other >= W) other -= W;
        var g = Math.sin(Math.PI * sh.ph / W);
        g *= g;
        y = PN.voiceTap(sh, sh.ph + 1) * g + PN.voiceTap(sh, other + 1) * (1 - g);
      } else sh.ph = 0;
      sh.w = (sh.w + 1) & 2047;
      data[i] = y;
    }
    var now = ctx.currentTime;
    // Lecture continue ; trop de retard (ou un trou) : on repart avec 120 ms d'avance.
    if (p.next < now + 0.02 || p.next > now + 0.5) p.next = now + 0.12;
    var node = ctx.createBufferSource();
    node.buffer = buf;
    node.connect(p.gain);
    node.start(p.next);
    p.next += buf.duration;
  },

  PeerNet_VoicePitch: function (ratio) {
    var V = PN.voice || (PN.voice = { players: {} });
    V.pitch = ratio;
  },

  PeerNet_VoiceGain: function (idPtr, gain) {
    var V = PN.voice;
    var p = V && V.players[UTF8ToString(idPtr)];
    if (p) p.gain.gain.setTargetAtTime(gain, PN.voiceContext().currentTime, 0.05);
  },

  PeerNet_VoiceRemove: function (idPtr) {
    var V = PN.voice;
    var id = UTF8ToString(idPtr);
    if (!V || !V.players[id]) return;
    try { V.players[id].gain.disconnect(); } catch (e) {}
    delete V.players[id];
  },

  PeerNet_CopyText: function (textPtr) {
    var text = UTF8ToString(textPtr);
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).catch(function () { window.prompt('Copiez ce lien :', text); });
    } else {
      window.prompt('Copiez ce lien :', text);
    }
  }
};

autoAddDeps(PeerNetLib, '$PN');
mergeInto(LibraryManager.library, PeerNetLib);
