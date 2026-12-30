"""The trial's own web site: pages that stay as they are, and a list of what was done on them. The pages stand in site/.

GET /<page>    a page of site/, for what stands under it too: /music/liked is music.html
GET /slow/<seconds>/<name>   a file of 30 MB that takes so long to come, as a download
POST /told     writes down a line, as the pages do when something is chosen or sent; "reset" empties the list
GET /told      the lines"""
import http.server, pathlib, threading, time, urllib.parse

PAGES = pathlib.Path(__file__).parent / 'site'


class Site(http.server.ThreadingHTTPServer):
    daemon_threads = True

    def __init__(self, port):
        super().__init__(('127.0.0.1', port), Handler)
        self.told, self.gate = [], threading.Lock()
        threading.Thread(target=self.serve_forever, daemon=True).start()


class Handler(http.server.BaseHTTPRequestHandler):
    protocol_version = 'HTTP/1.1'

    def answer(self, status, body, kind):
        self.send_response(status)
        self.send_header('Content-Type', f'{kind}; charset=utf-8')
        self.send_header('Content-Length', str(len(body)))
        self.send_header('Cache-Control', 'no-store')
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        if self.path == '/told':
            with self.server.gate:
                return self.answer(200, '\n'.join(self.server.told).encode(), 'text/plain')
        if self.path.startswith('/slow/'):
            return self.slow(*self.path.split('/')[2:4])
        page = PAGES / (self.path.split('?')[0].strip('/').split('/')[0] + '.html')
        if page.parent != PAGES or not page.is_file():
            return self.answer(404, b'There is no such page.', 'text/plain')
        self.answer(200, page.read_bytes(), 'text/html')

    def slow(self, seconds, name):
        parts, part = int(seconds) * 5, b'x' * (30_000_000 // (int(seconds) * 5))
        self.send_response(200)
        self.send_header('Content-Type', 'application/octet-stream')
        self.send_header('Content-Disposition', f'attachment; filename="{urllib.parse.unquote(name)}"')
        self.send_header('Content-Length', str(parts * len(part)))
        self.end_headers()
        try:
            for _ in range(parts):
                self.wfile.write(part)
                time.sleep(0.2)
        except OSError:
            pass  # the browser was closed

    def do_POST(self):
        line = self.rfile.read(int(self.headers.get('Content-Length', 0))).decode()
        with self.server.gate:
            if line == 'reset':
                self.server.told.clear()
            else:
                self.server.told.append(' '.join(line.split()))
        self.answer(200, b'', 'text/plain')

    def log_message(self, *_):
        pass
