"""Read GitHub API metadata with the runner's token when available."""

import json
import os
import time
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen


def read_api(url):
    if not url.startswith("https://api.github.com/"):
        raise ValueError("Expected a GitHub API URL.")
    request = Request(url, headers={"Accept": "application/vnd.github+json"})
    token = os.environ.get("GITHUB_TOKEN")
    if token:
        request.add_unredirected_header("Authorization", f"Bearer {token}")
    for attempt in range(2):
        try:
            with urlopen(request, timeout=60) as response:
                return json.load(response), response.headers
        except URLError as error:
            if attempt or isinstance(error, HTTPError) and error.code not in (403, 429) and error.code < 500:
                raise
            time.sleep(2)
