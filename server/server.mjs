// Turns a plan into a tower. The headset app sends { "plan": "..." } and gets Claude's reply back as it is written.
// The Claude key stays here, on the server, so it never ends up inside the APK.
import http from "node:http";
import { readFileSync } from "node:fs";
import Anthropic from "@anthropic-ai/sdk";

const PORT = Number(process.env.PORT ?? 8787);
const DAILY_TOWERS = Number(process.env.DAILY_TOWERS ?? 200); // a ceiling on what a public server can spend
const PER_MINUTE = 4; // towers one address may ask for
const PROMPT = readFileSync(new URL("./tower-prompt.txt", import.meta.url), "utf8");
const claude = new Anthropic();

let day = "", today = 0;
const recent = new Map(); // address -> times of its latest requests

function allowed(address) {
  const now = Date.now(), date = new Date(now).toISOString().slice(0, 10);
  if (date !== day) { day = date; today = 0; recent.clear(); }
  const times = (recent.get(address) ?? []).filter(t => now - t < 60_000);
  if (today >= DAILY_TOWERS || times.length >= PER_MINUTE) return false;
  recent.set(address, [...times, now]);
  today++;
  return true;
}

async function readPlan(req) {
  let body = "";
  for await (const chunk of req) if ((body += chunk).length > 4000) return "";
  try { return String(JSON.parse(body).plan ?? "").replace(/\s+/g, " ").replace(/[<>]/g, "").trim().slice(0, 240); } catch { return ""; }
}

const fail = (res, status, error) => {
  if (res.headersSent) return res.destroy(); // half a tower was sent, so let the app see a broken connection
  res.writeHead(status, { "content-type": "application/json" }).end(JSON.stringify({ error }));
};

http.createServer(async (req, res) => {
  if (req.method === "GET" && req.url === "/health") return res.end("ok");
  if (req.method !== "POST" || req.url !== "/tower") return fail(res, 404, "not_found");
  const plan = await readPlan(req).catch(() => "");
  if (plan.length < 4) return fail(res, 400, "no_plan");
  if (!allowed(req.socket.remoteAddress)) return fail(res, 429, "busy");

  const stream = claude.beta.messages.stream({
    model: "claude-opus-5-6",
    max_tokens: 16000,
    output_config: { effort: "low" }, // the player is waiting; raise it if towers feel generic
    betas: ["server-side-fallback-2026-07-01"],
    fallbacks: "default",
    messages: [{ role: "user", content: PROMPT.replace("{{PLAN}}", () => plan) }],
  });
  res.on("close", () => { if (!res.writableEnded) stream.abort(); });
  stream.on("text", text => {
    if (!res.headersSent) res.writeHead(200, { "content-type": "text/plain; charset=utf-8", "cache-control": "no-store" });
    res.write(text);
  });
  try {
    const message = await stream.finalMessage();
    if (message.stop_reason === "refusal") return fail(res, 422, "refused");
    if (!res.headersSent) return fail(res, 502, "empty");
    res.end();
  } catch (e) {
    if (e instanceof Anthropic.APIUserAbortError) return;
    console.error(e instanceof Anthropic.APIError ? `Claude API error ${e.status}: ${e.message}` : e);
    if (e instanceof Anthropic.RateLimitError) return fail(res, 429, "busy");
    fail(res, 502, "unavailable");
  }
}).listen(PORT, () => console.log(`Tower server on http://localhost:${PORT}`));
