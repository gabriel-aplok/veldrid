const SCROLL_THRESHOLD = 8;

const toggle = document.querySelector("[data-nav-toggle]");
const panel = document.querySelector("[data-nav-panel]");

if (toggle && panel) {
  const setOpen = (open) => {
    panel.hidden = !open;
    toggle.setAttribute("aria-expanded", String(open));
  };

  toggle.addEventListener("click", () => setOpen(panel.hidden));
  panel.addEventListener("click", (event) => {
    if (event.target.closest("a")) {
      setOpen(false);
    }
  });
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && !panel.hidden) {
      setOpen(false);
      toggle.focus();
    }
  });
}

const header = document.querySelector("[data-site-header]");
if (header) {
  let scrolled = false;
  let scheduled = 0;
  const update = () => {
    scheduled = 0;
    const next = window.scrollY > SCROLL_THRESHOLD;
    if (next === scrolled) {
      return;
    }
    scrolled = next;
    header.classList.toggle("is-scrolled", next);
  };

  document.addEventListener(
    "scroll",
    () => {
      if (!scheduled) {
        scheduled = requestAnimationFrame(update);
      }
    },
    { passive: true },
  );
  update();
}

const CSHARP_KEYWORDS = new Set([
  "using",
  "namespace",
  "class",
  "record",
  "struct",
  "public",
  "private",
  "protected",
  "internal",
  "static",
  "sealed",
  "abstract",
  "readonly",
  "var",
  "new",
  "return",
  "if",
  "else",
  "switch",
  "case",
  "for",
  "foreach",
  "while",
  "true",
  "false",
  "null",
  "this",
  "void",
  "bool",
  "int",
  "long",
  "float",
  "double",
  "string",
  "object",
]);

const appendToken = (fragment, className, text) => {
  if (className) {
    const span = document.createElement("span");
    span.className = className;
    span.textContent = text;
    fragment.appendChild(span);
  } else {
    fragment.appendChild(document.createTextNode(text));
  }
};

const detectLanguage = (text) => {
  const firstLine = text.trimStart().split("\n", 1)[0];
  if (/^(dotnet|adb|git|pwsh|powershell)\b/.test(firstLine)) {
    return "shell";
  }
  if (/^(using|namespace)\b/.test(firstLine) || /\b(class|record|struct)\s+\w+/.test(text)) {
    return "csharp";
  }
  return "";
};

const highlightShell = (text) => {
  const fragment = document.createDocumentFragment();
  const lines = text.split("\n");

  lines.forEach((line, lineIndex) => {
    if (lineIndex > 0) {
      fragment.appendChild(document.createTextNode("\n"));
    }

    if (/^\s*#/.test(line)) {
      appendToken(fragment, "tok-comment", line);
      return;
    }

    const tokenPattern = /\s+|"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'|--?[^\s]+|[^\s]+/g;
    let tokenIndex = 0;
    let firstToken = "";

    for (const match of line.matchAll(tokenPattern)) {
      const token = match[0];
      if (/^\s+$/.test(token)) {
        appendToken(fragment, "", token);
        continue;
      }

      if (token.startsWith('"') || token.startsWith("'")) {
        appendToken(fragment, "tok-string", token);
      } else if (token.startsWith("-")) {
        appendToken(fragment, "tok-option", token);
      } else if (tokenIndex === 0) {
        firstToken = token;
        appendToken(fragment, "tok-command", token);
      } else if (tokenIndex === 1 && firstToken === "dotnet") {
        appendToken(fragment, "tok-keyword", token);
      } else {
        appendToken(fragment, "", token);
      }
      tokenIndex += 1;
    }
  });

  return fragment;
};

const highlightCSharp = (text) => {
  const fragment = document.createDocumentFragment();
  const tokenPattern =
    /(\/\/[^\n]*)|("(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*')|\b([A-Za-z_]\w*)\b|(\b\d+(?:\.\d+)?[fFdDmMuUlL]?\b)/g;
  let lastIndex = 0;

  for (const match of text.matchAll(tokenPattern)) {
    if (match.index > lastIndex) {
      appendToken(fragment, "", text.slice(lastIndex, match.index));
    }

    const [token, comment, stringValue, word] = match;
    if (comment) {
      appendToken(fragment, "tok-comment", token);
    } else if (stringValue) {
      appendToken(fragment, "tok-string", token);
    } else if (word && CSHARP_KEYWORDS.has(word)) {
      appendToken(fragment, "tok-keyword", token);
    } else if (word && /^[A-Z]/.test(word)) {
      appendToken(fragment, "tok-type", token);
    } else if (!word) {
      appendToken(fragment, "tok-number", token);
    } else {
      appendToken(fragment, "", token);
    }

    lastIndex = match.index + token.length;
  }

  if (lastIndex < text.length) {
    appendToken(fragment, "", text.slice(lastIndex));
  }

  return fragment;
};

const highlightCodeBlocks = () => {
  for (const code of document.querySelectorAll("pre code")) {
    if (code.dataset.highlighted === "true") {
      continue;
    }

    const text = code.textContent;
    const language = code.dataset.language || detectLanguage(text);
    const highlighter = language === "shell" ? highlightShell : language === "csharp" ? highlightCSharp : null;
    if (!highlighter) {
      continue;
    }

    code.replaceChildren(highlighter(text));
    code.dataset.highlighted = "true";
  }
};

highlightCodeBlocks();
