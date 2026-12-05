mergeInto(LibraryManager.library, {
  VoiceInit: function () {
    if (window.giftRushVoice) return;
    var v = { state: 0, queue: [], playTime: {}, ctx: null, stream: null, node: null, source: null, active: false, ratio: 1, carry: 0 };
    window.giftRushVoice = v;
    v.encode = function (sample) {
      var BIAS = 0x84, CLIP = 32635;
      var s = Math.max(-1, Math.min(1, sample)) * 32767;
      var sign = s < 0 ? 0x80 : 0;
      if (sign) s = -s;
      if (s > CLIP) s = CLIP;
      s += BIAS;
      var exponent = 7;
      for (var mask = 0x4000; (s & mask) === 0 && exponent > 0; exponent--, mask >>= 1) {}
      var mantissa = (s >> (exponent + 3)) & 0x0f;
      return ~(sign | (exponent << 4) | mantissa) & 0xff;
    };
    v.decode = function (u) {
      u = ~u & 0xff;
      var sign = u & 0x80, exponent = (u >> 4) & 0x07, mantissa = u & 0x0f;
      var sample = ((mantissa << 3) + 0x84) << exponent;
      sample -= 0x84;
      return (sign ? -sample : sample) / 32768;
    };
  },
  VoiceRequest: function () {
    var v = window.giftRushVoice;
    if (!v || v.state !== 0) return;
    v.state = 1;
    navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: true } }).then(function (stream) {
      v.stream = stream;
      v.ctx = v.ctx || new (window.AudioContext || window.webkitAudioContext)();
      v.source = v.ctx.createMediaStreamSource(stream);
      v.node = v.ctx.createScriptProcessor(4096, 1, 1);
      v.ratio = v.ctx.sampleRate / 8000;
      v.node.onaudioprocess = function (e) {
        if (!v.active) return;
        var input = e.inputBuffer.getChannelData(0);
        var pos = v.carry;
        while (pos < input.length) {
          v.queue.push(v.encode(input[Math.floor(pos)]));
          pos += v.ratio;
        }
        v.carry = pos - input.length;
        if (v.queue.length > 16000) v.queue.splice(0, v.queue.length - 16000);
      };
      v.source.connect(v.node);
      var sink = v.ctx.createGain();
      sink.gain.value = 0;
      v.node.connect(sink);
      sink.connect(v.ctx.destination);
      v.state = 2;
    }).catch(function () { v.state = 3; });
  },
  VoiceState: function () {
    var v = window.giftRushVoice;
    return v ? v.state : 0;
  },
  VoiceSetActive: function (active) {
    var v = window.giftRushVoice;
    if (!v) return;
    v.active = active !== 0;
    if (v.ctx && v.ctx.state === "suspended") v.ctx.resume();
    if (!v.active) v.queue.length = 0;
  },
  VoiceRead: function (buffer, max) {
    var v = window.giftRushVoice;
    if (!v || v.queue.length === 0) return 0;
    var count = Math.min(max, v.queue.length);
    for (var i = 0; i < count; i++) HEAPU8[buffer + i] = v.queue[i];
    v.queue.splice(0, count);
    return count;
  },
  VoicePlay: function (speaker, buffer, length, volume) {
    var v = window.giftRushVoice;
    if (!v || length <= 0) return;
    v.ctx = v.ctx || new (window.AudioContext || window.webkitAudioContext)();
    if (v.ctx.state === "suspended") v.ctx.resume();
    var audio = v.ctx.createBuffer(1, length, 8000);
    var data = audio.getChannelData(0);
    for (var i = 0; i < length; i++) data[i] = v.decode(HEAPU8[buffer + i]);
    var source = v.ctx.createBufferSource();
    source.buffer = audio;
    var gain = v.ctx.createGain();
    gain.gain.value = volume;
    source.connect(gain);
    gain.connect(v.ctx.destination);
    var now = v.ctx.currentTime;
    var start = Math.max(now + 0.06, v.playTime[speaker] || 0);
    if (start - now > 0.6) start = now + 0.06;
    source.start(start);
    v.playTime[speaker] = start + audio.duration;
  }
});
