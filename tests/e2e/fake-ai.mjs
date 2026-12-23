#!/usr/bin/env node
// A fake OpenAI-compatible AI for trying out MatLan and for tests/e2e/flow.mjs: never a real key, never a real provider.
//   node tests/e2e/fake-ai.mjs [port]     (default 7097)     then start MatLan with MATAI_URL=http://localhost:7097/v1 MATAI_KEY=x
// As strict as the real ones: JSON mode without the word "json" in a message of the user is refused (ChatGPT), the model "vision" has no provider (MatAi without one).
// Words in the request: "fail" answers HTTP 500, "slowly" waits 3 s, "garbage" answers text without JSON.
import http from 'node:http';

const port = Number(process.argv[2] || 7097);
const words = [
  { term: 'la tienda de campaña', meaning: 'das Zelt', pos: 'noun', example: 'Dormimos en la *tienda de campaña*.', exampleMeaning: 'Wir schlafen im Zelt.' },
  { term: 'la linterna', meaning: 'die Taschenlampe', pos: 'noun', example: '¿Dónde está la *linterna*?', exampleMeaning: 'Wo ist die Taschenlampe?' },
  { term: 'encender', meaning: 'anzünden / einschalten', pos: 'verb', example: 'Voy a *encender* el fuego.', exampleMeaning: 'Ich zünde das Feuer an.' },
  { term: 'el bosque', meaning: 'der Wald', pos: 'noun', example: 'El *bosque* es muy tranquilo.', exampleMeaning: 'Der Wald ist sehr ruhig.' },
];

const textOf = content => (typeof content === 'string' ? content : (content || []).filter(p => p.type === 'text').map(p => p.text).join('\n'));

function answer(messages) {
  const system = messages.filter(m => m.role === 'system').map(m => textOf(m.content)).join('\n');
  const last = textOf(messages.findLast(m => m.role === 'user')?.content);
  if (system.includes('"reply"')) {
    if (/Start the conversation\./.test(last)) {
      return { reply: '¡Hola! Bienvenido. ¿Qué desea tomar?', replyMeaning: 'Hallo! Willkommen. Was möchten Sie trinken?', correction: null, words: [{ term: 'desear', meaning: 'wünschen' }], ideas: ['Un café, por favor.', '¿Qué me recomienda?'] };
    }
    return { reply: 'Muy bien. ¿Lo quiere con leche?', replyMeaning: 'Sehr gut. Möchten Sie ihn mit Milch?', correction: /quiero/.test(last) ? null : { better: 'Quiero un café, por favor.', why: 'Mit „yo“ heißt es „quiero“.' }, words: [{ term: 'la leche', meaning: 'die Milch' }], ideas: ['Sí, con leche.', 'No, solo.'] };
  }
  if (system.includes('"explanation"')) { return { explanation: 'So grüßt man zu jeder Tageszeit.', hook: 'Denk an „Hallo“ ohne H: Das H ist stumm.' }; }
  if (system.includes('one entry of a vocabulary list')) { return { title: '', words: [words[3]] }; }
  if (system.includes('"words"')) { return { title: 'Camping', words }; }
  return { message: 'Hello from the fake AI.' };
}

http.createServer(async (req, res) => {
  const send = (status, body) => { res.writeHead(status, { 'Content-Type': 'application/json' }); res.end(JSON.stringify(body)); };
  if (req.method === 'GET' && req.url.endsWith('/models')) { send(200, { object: 'list', data: [{ id: 'default', object: 'model' }] }); return; }
  let body = '';
  for await (const chunk of req) { body += chunk; }
  const payload = JSON.parse(body || '{}');
  const messages = payload.messages || [];
  const asked = textOf(messages.findLast(m => m.role === 'user')?.content);
  if (payload.model === 'vision') { send(503, { error: { message: "The model 'vision' has no provider yet." } }); return; }
  if (payload.response_format?.type === 'json_object' && !messages.some(m => m.role === 'user' && /json/i.test(textOf(m.content)))) {
    send(502, { error: { message: "Response input messages must contain the word 'json' in some form to use 'text.format' of type 'json_object'." } });
    return;
  }
  if (/\bslowly\b/.test(asked)) { await new Promise(r => setTimeout(r, 3000)); }
  if (/\bfail\b/.test(asked)) { send(500, { error: { message: 'The fake AI failed on purpose.' } }); return; }
  const content = /\bgarbage\b/.test(asked) ? 'Sure, here are some words.' : JSON.stringify(answer(messages));
  const usage = { prompt_tokens: 100, completion_tokens: 50, total_tokens: 150 };
  if (payload.stream) {
    res.writeHead(200, { 'Content-Type': 'text/event-stream' });
    res.write(`data: ${JSON.stringify({ choices: [{ index: 0, delta: { content } }] })}\n\n`);
    res.write(`data: ${JSON.stringify({ choices: [{ index: 0, delta: {}, finish_reason: 'stop' }], usage })}\n\n`);
    res.end('data: [DONE]\n\n');
    return;
  }
  send(200, { id: 'fake', object: 'chat.completion', model: payload.model, choices: [{ index: 0, message: { role: 'assistant', content }, finish_reason: 'stop' }], usage });
}).listen(port, () => console.log(`fake-ai listening on http://localhost:${port}/v1`));
