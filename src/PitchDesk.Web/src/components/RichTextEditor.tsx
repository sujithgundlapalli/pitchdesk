import { EditorContent, useEditor, type Editor } from '@tiptap/react'
import StarterKit from '@tiptap/starter-kit'
import { FontSize, TextStyle } from '@tiptap/extension-text-style'
import { useCallback, useEffect, useRef } from 'react'

const escapeHtml = (value: string) =>
  value.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')

/**
 * ProseMirror's default plain-text paste makes every newline a new paragraph, which
 * spreads a pasted signature into five separately-spaced blocks.
 *
 * Text pasted from a plain editor follows the opposite convention, and it is the one
 * people actually expect: a single newline is a line break, a blank line is a paragraph
 * break. Reproducing that means what lands in the editor matches what was copied.
 */
function plainTextToHtml(text: string): string {
  const normalised = text
    .replace(/\r\n?/g, '\n')
    .replace(/^\n+|\n+$/g, '')

  if (normalised.length === 0) return ''

  return normalised
    .split(/\n[ \t]*\n/)
    .map((block) =>
      block.length === 0
        ? '<p></p>'
        : `<p>${block.split('\n').map(escapeHtml).join('<br>')}</p>`,
    )
    .join('')
}

/**
 * Matches the base size applied to outgoing mail in EmailSender, so the editor is a
 * truthful preview rather than a different rendering of the same words.
 */
const SIZES = [
  { label: 'Small', value: '12px' },
  { label: 'Normal', value: '' },
  { label: 'Large', value: '16px' },
  { label: 'Larger', value: '18px' },
]

interface Props {
  value: string
  onChange: (html: string) => void
  placeholder?: string
}

export function RichTextEditor({ value, onChange, placeholder }: Props) {
  // handlePaste is configured before the editor exists, so reach it through a ref.
  const editorRef = useRef<Editor | null>(null)

  const editor = useEditor({
    extensions: [
      StarterKit.configure({
        heading: { levels: [2, 3] },
        link: { openOnClick: false, autolink: true, HTMLAttributes: { rel: 'noopener noreferrer' } },
      }),
      TextStyle,
      FontSize,
    ],
    content: value,
    onUpdate: ({ editor: instance }) => onChange(instance.getHTML()),
    editorProps: {
      attributes: {
        'aria-label': placeholder ?? 'Email body',
      },
      handlePaste: (_view, event) => {
        const text = event.clipboardData?.getData('text/plain')
        const html = event.clipboardData?.getData('text/html')

        // Anything carrying an HTML flavour (Word, Outlook, a web page) already has real
        // structure - leave TipTap to handle it. Only plain text needs interpreting.
        if (html || !text || !text.includes('\n')) return false

        const converted = plainTextToHtml(text)
        if (converted.length === 0) return false

        event.preventDefault()
        editorRef.current?.commands.insertContent(converted)
        return true
      },
    },
  })

  useEffect(() => {
    editorRef.current = editor
  }, [editor])

  // Keep the editor in step when the parent swaps the whole document, e.g. when a
  // different template is selected. Comparing first avoids stomping the caret.
  useEffect(() => {
    if (editor && value !== editor.getHTML()) {
      editor.commands.setContent(value, { emitUpdate: false })
    }
  }, [value, editor])

  const setLink = useCallback(() => {
    if (!editor) return

    const existing = editor.getAttributes('link').href as string | undefined
    const input = window.prompt('Link URL (leave empty to remove)', existing ?? 'https://')

    if (input === null) return

    if (input.trim() === '') {
      editor.chain().focus().extendMarkRange('link').unsetLink().run()
      return
    }

    editor.chain().focus().extendMarkRange('link').setLink({ href: input.trim() }).run()
  }, [editor])

  if (!editor) return <div className="editor-shell" style={{ minHeight: 260 }} />

  const button = (label: string, active: boolean, action: () => void, title: string) => (
    <button type="button" title={title} className={active ? 'on' : ''} onMouseDown={(e) => e.preventDefault()} onClick={action}>
      {label}
    </button>
  )

  return (
    <div className="editor-shell">
      <div className="editor-toolbar">
        {button('B', editor.isActive('bold'), () => editor.chain().focus().toggleBold().run(), 'Bold')}
        {button('I', editor.isActive('italic'), () => editor.chain().focus().toggleItalic().run(), 'Italic')}
        {button('U', editor.isActive('underline'), () => editor.chain().focus().toggleUnderline().run(), 'Underline')}
        {button('S', editor.isActive('strike'), () => editor.chain().focus().toggleStrike().run(), 'Strikethrough')}
        <span className="sep" />
        {button('H2', editor.isActive('heading', { level: 2 }), () => editor.chain().focus().toggleHeading({ level: 2 }).run(), 'Heading')}
        {button('H3', editor.isActive('heading', { level: 3 }), () => editor.chain().focus().toggleHeading({ level: 3 }).run(), 'Subheading')}
        <span className="sep" />
        {button('• List', editor.isActive('bulletList'), () => editor.chain().focus().toggleBulletList().run(), 'Bulleted list')}
        {button('1. List', editor.isActive('orderedList'), () => editor.chain().focus().toggleOrderedList().run(), 'Numbered list')}
        {button('❝', editor.isActive('blockquote'), () => editor.chain().focus().toggleBlockquote().run(), 'Quote')}
        <span className="sep" />
        <select
          className="editor-size"
          title="Font size"
          value={(editor.getAttributes('textStyle').fontSize as string) ?? ''}
          onChange={(event) => {
            const size = event.target.value
            if (size) editor.chain().focus().setFontSize(size).run()
            else editor.chain().focus().unsetFontSize().run()
          }}
        >
          {SIZES.map((size) => (
            <option key={size.label} value={size.value}>{size.label}</option>
          ))}
        </select>
        <span className="sep" />
        {button('Link', editor.isActive('link'), setLink, 'Insert or edit a link')}
        {button('Clear', false, () => editor.chain().focus().unsetAllMarks().clearNodes().run(), 'Strip formatting')}
      </div>
      <EditorContent editor={editor} />
      <div className="editor-foot">
        Shown at the size recipients will see. Pasted text keeps its layout; when typing,{' '}
        <strong>Enter</strong> starts a paragraph and <strong>Shift+Enter</strong> a new line.
      </div>
    </div>
  )
}
