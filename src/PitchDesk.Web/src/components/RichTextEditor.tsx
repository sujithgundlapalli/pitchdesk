import { EditorContent, useEditor } from '@tiptap/react'
import StarterKit from '@tiptap/starter-kit'
import { useCallback, useEffect } from 'react'

interface Props {
  value: string
  onChange: (html: string) => void
  placeholder?: string
}

export function RichTextEditor({ value, onChange, placeholder }: Props) {
  const editor = useEditor({
    extensions: [
      StarterKit.configure({
        heading: { levels: [2, 3] },
        link: { openOnClick: false, autolink: true, HTMLAttributes: { rel: 'noopener noreferrer' } },
      }),
    ],
    content: value,
    onUpdate: ({ editor: instance }) => onChange(instance.getHTML()),
    editorProps: {
      attributes: {
        'aria-label': placeholder ?? 'Email body',
      },
    },
  })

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
        {button('Link', editor.isActive('link'), setLink, 'Insert or edit a link')}
        {button('Clear', false, () => editor.chain().focus().unsetAllMarks().clearNodes().run(), 'Strip formatting')}
      </div>
      <EditorContent editor={editor} />
    </div>
  )
}
