// Minimaler statischer Server für das Sprite-Lab: node serve.js  ->  http://localhost:5178
const http = require("http"), fs = require("fs"), path = require("path");
const root = path.resolve(__dirname, "..", "..");   // Repo-Wurzel, damit auch art/ erreichbar ist
const types = { ".html": "text/html; charset=utf-8", ".js": "text/javascript", ".png": "image/png", ".json": "application/json", ".md": "text/plain; charset=utf-8" };
http.createServer((req, res) => {
  let p = decodeURIComponent(new URL(req.url, "http://x").pathname);
  if (p === "/") { res.writeHead(302, { Location: "/tools/sprite-lab/index.html" }); return res.end(); }
  const file = path.join(root, p);
  if (!file.startsWith(root)) { res.writeHead(403); return res.end(); }
  fs.readFile(file, (err, data) => {
    if (err) { res.writeHead(404); return res.end("not found"); }
    res.writeHead(200, { "Content-Type": types[path.extname(file)] || "application/octet-stream", "Cache-Control": "no-store" });
    res.end(data);
  });
}).listen(5178, "127.0.0.1", () => console.log("Sprite-Lab: http://localhost:5178"));
