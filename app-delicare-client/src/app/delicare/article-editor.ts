import { Editor, Extension, mergeAttributes } from '@tiptap/core';
import { Image } from '@tiptap/extension-image';
import { Link } from '@tiptap/extension-link';
import { Table } from '@tiptap/extension-table';
import { TableCell } from '@tiptap/extension-table-cell';
import { TableHeader } from '@tiptap/extension-table-header';
import { TableRow } from '@tiptap/extension-table-row';
import { Underline } from '@tiptap/extension-underline';
import { DOMSerializer, Slice } from '@tiptap/pm/model';
import { StarterKit } from '@tiptap/starter-kit';

/**
 * PORTAL-BV-1 (D-234): trình soạn bài viết trang khách – Tiptap 2 (giấy phép MIT), đóng gói cùng ứng dụng (không CDN), chỉ tải khi mở màn Viết bài.
 * Khuôn nội dung khớp danh sách thẻ máy chủ cho giữ (PortalArticleHtml): đoạn, tiêu đề 2 / 3, trích dẫn, danh sách, đậm / nghiêng / gạch chân, liên kết, bảng, ảnh.
 * Màn quản trị là JS thuần nên bọc thành một đối tượng nhỏ (ArticleEditor), gọi qua DC_HOST.articleEditor().
 */
export interface ArticleEditorOptions {
  element: HTMLElement;
  html: string;
  label: string;
  onChange: () => void;
  onState: () => void;
  /** Ảnh trong bài nằm sau đăng nhập khi còn nháp → màn tự lấy blob rồi trả đường dẫn tạm. */
  loadImage: (fileId: string) => Promise<string | null>;
  /** Tải ảnh lên, trả mã tệp; null = lỗi (màn đã báo). */
  uploadImage: (file: File) => Promise<string | null>;
  notify: (message: string) => void;
}

export interface ArticleEditor {
  html(): string;
  setHtml(html: string): void;
  isEmpty(): boolean;
  focus(): void;
  /** Kiểu đoạn tại con trỏ: p / h2 / h3 / quote. */
  block(): string;
  is(name: string): boolean;
  can(name: 'undo' | 'redo'): boolean;
  run(name: string, arg?: string): void;
  link(): string;
  insertImage(fileId: string, alt: string): void;
  destroy(): void;
}

const IMAGE_URL = '/api/RetailPortal/ArticleImage?id=';
const imageId = (src: string | null) => /ArticleImage\?id=([0-9a-f-]{36})/i.exec(src ?? '')?.[1] ?? null;
const ALIGN = ['left', 'center', 'right'];

/** Căn đoạn bằng lớp al-* (máy chủ bỏ mọi style). */
const Align = Extension.create({
  name: 'align',
  addGlobalAttributes() {
    return [
      {
        types: ['paragraph', 'heading'],
        attributes: {
          align: {
            default: null,
            parseHTML: (el) => {
              const v = ALIGN.find((a) => el.classList.contains('al-' + a)) ?? (el.style.textAlign || el.getAttribute('align') || '').toLowerCase();
              return v === 'center' || v === 'right' ? v : null;
            },
            renderHTML: (a) => (a['align'] ? { class: 'al-' + a['align'] } : {}),
          },
        },
      },
    ];
  },
});

/** Dán từ Word / Google Docs / trang web: giữ tiêu đề, đậm, nghiêng, danh sách, bảng; bỏ phông, màu, cỡ chữ. */
export function cleanPasted(html: string, onImage?: () => void): string {
  const doc = new DOMParser().parseFromString(html, 'text/html');
  const body = doc.body;
  body.querySelectorAll('style,script,meta,link,title,xml').forEach((e) => e.remove());
  // Google Docs bọc cả bài trong <b style="font-weight:normal">.
  body.querySelectorAll<HTMLElement>('b,strong').forEach((e) => {
    if (/^(normal|400)$/.test(e.style.fontWeight)) e.replaceWith(...Array.from(e.childNodes));
  });
  wordLists(doc, body);
  // <o:p>, <v:shape>… của Word: bỏ thẻ, giữ chữ.
  body.querySelectorAll('*').forEach((e) => {
    if (e.tagName.includes(':')) e.replaceWith(...Array.from(e.childNodes));
  });
  // Tiêu đề: cấp cao nhất trong đoạn dán → Tiêu đề lớn, các cấp dưới → Tiêu đề nhỏ.
  const heads = Array.from(body.querySelectorAll('h1,h2,h3,h4,h5,h6'));
  const top = Math.min(...heads.map((h) => +h.tagName[1]));
  heads.forEach((h) => rename(doc, h, +h.tagName[1] === top ? 'h2' : 'h3'));
  let dropped = false;
  body.querySelectorAll('img').forEach((i) => {
    if (i.dataset['src']) i.setAttribute('src', i.dataset['src']); // chép dán trong chính trình soạn
    if (!imageId(i.getAttribute('src'))) {
      dropped = true;
      i.remove();
    }
  });
  if (dropped) onImage?.();
  body.querySelectorAll('a').forEach((a) => {
    if (!/^(https?:|mailto:|tel:)/i.test(a.getAttribute('href') ?? '')) a.replaceWith(...Array.from(a.childNodes));
  });
  body.querySelectorAll<HTMLElement>('*').forEach((e) => {
    const align = (e.style?.textAlign || e.getAttribute('align') || '').toLowerCase();
    const weight = e.style?.fontWeight, italic = e.style?.fontStyle === 'italic', underline = /underline/.test(e.style?.textDecoration ?? '');
    const own = Array.from(e.classList).filter((c) => /^al-(left|center|right)$/.test(c));
    e.removeAttribute('style');
    e.removeAttribute('class');
    if (own.length) e.className = own.join(' ');
    else if ((align === 'center' || align === 'right') && /^(P|H2|H3|DIV)$/.test(e.tagName)) e.className = 'al-' + align;
    if (e.tagName === 'SPAN') {
      if (underline) wrap(doc, e, 'u');
      if (italic) wrap(doc, e, 'em');
      if (weight === 'bold' || +weight >= 600) wrap(doc, e, 'strong');
    }
  });
  // Khoảng trắng cứng và đoạn trống Word chèn để giãn dòng.
  const walk = doc.createTreeWalker(body, NodeFilter.SHOW_TEXT);
  while (walk.nextNode()) walk.currentNode.nodeValue = (walk.currentNode.nodeValue ?? '').replace(/\u00a0+/g, ' ');
  body.querySelectorAll('p').forEach((p) => {
    if (!p.textContent?.trim() && !p.querySelector('img') && !p.closest('td,th,li')) p.remove();
  });
  return body.innerHTML;
}

function rename(doc: Document, e: Element, tag: string): void {
  if (e.tagName.toLowerCase() === tag) return;
  const n = doc.createElement(tag);
  Array.from(e.attributes).forEach((a) => n.setAttribute(a.name, a.value));
  n.append(...Array.from(e.childNodes));
  e.replaceWith(n);
}

function wrap(doc: Document, e: Element, tag: string): void {
  const n = doc.createElement(tag);
  n.append(...Array.from(e.childNodes));
  e.append(n);
}

/** Word để danh sách thành các đoạn MsoListParagraph kèm dấu đầu dòng viết sẵn → dựng lại ul / ol. */
function wordLists(doc: Document, body: HTMLElement): void {
  const isItem = (e: Element | null): e is HTMLElement => !!e && e.tagName === 'P' && /mso-list:\s*l\d+/i.test(e.getAttribute('style') ?? '');
  Array.from(body.querySelectorAll('p')).forEach((p) => {
    if (!p.isConnected || !isItem(p)) return;
    const group: HTMLElement[] = [];
    for (let e: Element | null = p; isItem(e); e = e.nextElementSibling) group.push(e);
    const root = doc.createElement('div');
    const stack: { level: number; list: HTMLElement }[] = [];
    group.forEach((item) => {
      const level = +(/level(\d+)/i.exec(item.getAttribute('style') ?? '')?.[1] ?? 1);
      const mark = takeMarker(item);
      while (stack.length && stack[stack.length - 1].level > level) stack.pop();
      if (!stack.length || stack[stack.length - 1].level < level) {
        const list = doc.createElement(/^\s*(\d+|[a-zA-Z]|[ivxIVX]+)[.)]/.test(mark) ? 'ol' : 'ul');
        (stack.length ? (stack[stack.length - 1].list.lastElementChild ?? stack[stack.length - 1].list) : root).append(list);
        stack.push({ level, list });
      }
      const li = doc.createElement('li');
      const text = doc.createElement('p');
      text.append(...Array.from(item.childNodes));
      li.append(text);
      stack[stack.length - 1].list.append(li);
    });
    group[0].before(...Array.from(root.childNodes));
    group.forEach((e) => e.remove());
  });
}

/** Lấy và bỏ dấu đầu dòng (·, 1., a)…) mà Word chèn vào chữ. */
function takeMarker(item: HTMLElement): string {
  const span = Array.from(item.querySelectorAll('span')).find((s) => /mso-list:\s*Ignore/i.test(s.getAttribute('style') ?? ''));
  if (!span) return '';
  const text = span.textContent ?? '';
  span.remove();
  return text;
}

export function createArticleEditor(o: ArticleEditorOptions): ArticleEditor {
  const ArticleImage = Image.extend({
    // data-src: ProseMirror dựng thẻ này trong trang trước khi có khung ảnh riêng, để src thì trình duyệt tải đường công khai (ảnh nháp → 404). html() đổi lại src.
    renderHTML({ HTMLAttributes }) {
      return ['img', mergeAttributes({ 'data-src': HTMLAttributes['src'], alt: HTMLAttributes['alt'] ?? '' })];
    },
    parseHTML() {
      return [{ tag: 'img[src]', getAttrs: (el) => (imageId((el as HTMLElement).getAttribute('src')) ? null : false) }];
    },
    addNodeView() {
      return ({ node }) => {
        const img = document.createElement('img');
        img.alt = node.attrs['alt'] ?? '';
        const id = imageId(node.attrs['src']);
        if (id) o.loadImage(id).then((u) => (u ? (img.src = u) : (img.alt = 'Không mở được ảnh')));
        return { dom: img, ignoreMutation: () => true };
      };
    },
  });
  const editor = new Editor({
    element: o.element,
    content: o.html,
    extensions: [
      StarterKit.configure({ heading: { levels: [2, 3] }, code: false, codeBlock: false, strike: false, horizontalRule: false }),
      Underline,
      Align,
      Link.configure({ openOnClick: false, autolink: true, protocols: ['mailto', 'tel'], HTMLAttributes: { target: null, rel: 'noopener' }, validate: (h) => /^(https?:|mailto:|tel:)/i.test(h) }),
      Table.configure({ resizable: false }),
      TableRow,
      TableHeader,
      TableCell,
      ArticleImage,
    ],
    editorProps: {
      attributes: { class: 'dc-article', role: 'textbox', 'aria-multiline': 'true', 'aria-label': o.label },
      transformPastedHTML: (html) => cleanPasted(html, () => o.notify('Ảnh trong tài liệu không dán kèm được. Dùng nút Ảnh để thêm.')),
      handlePaste: (view, e, slice) => {
        // Dán vào dòng trống: thay cả dòng, để đoạn đầu giữ kiểu và căn lề của nó (mặc định chữ bị nhập vào dòng cũ).
        const { $from, empty } = view.state.selection;
        if (empty && $from.depth === 1 && !$from.parent.content.size && slice.content.childCount > 1 && e.clipboardData?.getData('text/html')) {
          view.dispatch(view.state.tr.replaceRange($from.before(), $from.after(), new Slice(slice.content, 0, 0)).scrollIntoView());
          return true;
        }
        const files = Array.from(e.clipboardData?.files ?? []).filter((f) => f.type.startsWith('image/'));
        if (!files.length || e.clipboardData?.getData('text/html')) return false;
        void addImages(files);
        return true;
      },
      handleDrop: (_v, e, _s, moved) => {
        const files = Array.from((e as DragEvent).dataTransfer?.files ?? []).filter((f) => f.type.startsWith('image/'));
        if (moved || !files.length) return false;
        e.preventDefault();
        void addImages(files);
        return true;
      },
    },
    onUpdate: () => o.onChange(),
    onTransaction: () => o.onState(),
  });
  const insertImage = (fileId: string, alt: string) => {
    editor.chain().focus().insertContent([{ type: 'image', attrs: { src: IMAGE_URL + fileId, alt } }, { type: 'paragraph' }]).run();
  };
  async function addImages(files: File[]): Promise<void> {
    for (const f of files) {
      const id = await o.uploadImage(f);
      if (id && !editor.isDestroyed) insertImage(id, '');
    }
  }
  const align = (v: string | null) => {
    editor.chain().focus().updateAttributes('paragraph', { align: v }).updateAttributes('heading', { align: v }).run();
  };
  const c = () => editor.chain().focus();
  const commands: Record<string, (arg?: string) => void> = {
    p: () => c().clearNodes().run(),
    h2: () => c().clearNodes().setHeading({ level: 2 }).run(),
    h3: () => c().clearNodes().setHeading({ level: 3 }).run(),
    quote: () => c().clearNodes().toggleBlockquote().run(),
    bold: () => c().toggleBold().run(),
    italic: () => c().toggleItalic().run(),
    underline: () => c().toggleUnderline().run(),
    bullet: () => c().toggleBulletList().run(),
    ordered: () => c().toggleOrderedList().run(),
    left: () => align(null),
    center: () => align('center'),
    right: () => align('right'),
    undo: () => c().undo().run(),
    redo: () => c().redo().run(),
    table: () => c().insertTable({ rows: 3, cols: 3, withHeaderRow: true }).run(),
    rowAfter: () => c().addRowAfter().run(),
    colAfter: () => c().addColumnAfter().run(),
    delRow: () => c().deleteRow().run(),
    delCol: () => c().deleteColumn().run(),
    delTable: () => c().deleteTable().run(),
    link: (href) => {
      if (!href) c().extendMarkRange('link').unsetLink().run();
      else if (editor.state.selection.empty && !editor.isActive('link')) c().insertContent({ type: 'text', text: href.replace(/^(mailto:|tel:)/, ''), marks: [{ type: 'link', attrs: { href } }] }).run();
      else c().extendMarkRange('link').setLink({ href }).run();
    },
    alt: (text) => c().updateAttributes('image', { alt: text ?? '' }).run(),
  };
  return {
    html: () => {
      const doc = document.implementation.createHTMLDocument('');
      doc.body.append(DOMSerializer.fromSchema(editor.schema).serializeFragment(editor.state.doc.content, { document: doc }));
      doc.body.querySelectorAll('img').forEach((i) => {
        i.setAttribute('src', i.dataset['src'] ?? '');
        i.removeAttribute('data-src');
      });
      return doc.body.innerHTML;
    },
    setHtml: (html) => void editor.commands.setContent(html, false),
    isEmpty: () => !editor.getText().trim() && !editor.getJSON().content?.some((n) => JSON.stringify(n).includes('"type":"image"')),
    focus: () => void editor.commands.focus(),
    block: () => (editor.isActive('heading', { level: 2 }) ? 'h2' : editor.isActive('heading', { level: 3 }) ? 'h3' : editor.isActive('blockquote') ? 'quote' : 'p'),
    is: (n) =>
      n === 'left' ? !editor.isActive({ align: 'center' }) && !editor.isActive({ align: 'right' })
      : n === 'center' || n === 'right' ? editor.isActive({ align: n })
      : editor.isActive(({ bullet: 'bulletList', ordered: 'orderedList' } as Record<string, string>)[n] ?? n),
    can: (n) => (n === 'undo' ? editor.can().undo() : editor.can().redo()),
    run: (n, arg) => commands[n]?.(arg),
    link: () => String(editor.getAttributes('link')['href'] ?? ''),
    insertImage,
    destroy: () => editor.destroy(),
  };
}
