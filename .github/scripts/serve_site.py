import argparse
import functools
import http.server
import os

# Serves a published gallery as gallery/wrangler.jsonc does: a file by its path, and index.html with 200 for an address
# that is no file, so a nested page opens by its own address. For tests on this machine only, never as a host.


class SiteHandler(http.server.SimpleHTTPRequestHandler):
    # The types are named, since some systems map .js to text/plain and older Pythons know no .wasm.
    extensions_map = {
        **http.server.SimpleHTTPRequestHandler.extensions_map,
        ".js": "text/javascript",
        ".mjs": "text/javascript",
        ".wasm": "application/wasm",
        ".json": "application/json",
    }

    def send_head(self):
        if not os.path.exists(self.translate_path(self.path)):
            self.path = "/index.html"
        return super().send_head()


def main():
    parser = argparse.ArgumentParser(description="Serve a published gallery on localhost.")
    parser.add_argument("folder", help="the wwwroot folder of the publish")
    parser.add_argument("--port", type=int, default=5080)
    args = parser.parse_args()
    if not os.path.isfile(os.path.join(args.folder, "index.html")):
        raise SystemExit(f"No index.html in {args.folder}")
    handler = functools.partial(SiteHandler, directory=args.folder)
    with http.server.ThreadingHTTPServer(("127.0.0.1", args.port), handler) as server:
        print(f"Serving {args.folder} at http://127.0.0.1:{args.port}/", flush=True)
        server.serve_forever()


if __name__ == "__main__":
    main()
