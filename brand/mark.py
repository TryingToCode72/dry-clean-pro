# Generates the Best Clean mark as SVG (full and small variants)
def svg(small=False, size=256, dot=True):
    sw = 26 if small else 17          # hanger stroke
    rx = 60 if small else 58
    hook = ('M108 74 A20 20 0 1 1 136 92 Q128 97 128 108' if small else
            'M112 70 A16 16 0 1 1 134 85 Q128 89 128 100')
    body = ('M128 112 L46 166 Q34 176 50 180 L206 180 Q222 176 210 166 Z' if small else
            'M128 100 L50 158 Q38 168 54 172 L202 172 Q218 168 206 158 Z')
    sparkle = '' if small else '''
    <path d="M196 40 C198 54 202 58 216 60 C202 62 198 66 196 80 C194 66 190 62 176 60 C190 58 194 54 196 40 Z" fill="#fff"/>
''' + ('<circle cx="222" cy="92" r="6" fill="#fff" opacity=".85"/>' if dot else '')
    hl = '' if small else '''
    <rect x="8" y="8" width="240" height="240" rx="58" fill="url(#hl)"/>
    <rect x="9" y="9" width="238" height="238" rx="57" fill="none" stroke="#fff" stroke-opacity=".22" stroke-width="2"/>'''
    shadow = '' if small else '<path d="%s" transform="translate(0 6)" fill="none" stroke="#05394a" stroke-opacity=".28" stroke-width="%d" stroke-linecap="round" stroke-linejoin="round"/>' % (hook + ' ' + body, sw)
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 256 256">
  <defs>
    <linearGradient id="bg" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="#06B6D4"/><stop offset=".55" stop-color="#0E7490"/><stop offset="1" stop-color="#059669"/>
    </linearGradient>
    <linearGradient id="hl" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0" stop-color="#fff" stop-opacity=".26"/><stop offset=".5" stop-color="#fff" stop-opacity="0"/>
    </linearGradient>
  </defs>
  <rect x="{4 if small else 8}" y="{4 if small else 8}" width="{248 if small else 240}" height="{248 if small else 240}" rx="{rx}" fill="url(#bg)"/>{hl}
  {shadow}
  <path d="{hook} {body}" fill="none" stroke="#fff" stroke-width="{sw}" stroke-linecap="round" stroke-linejoin="round"/>{sparkle}
</svg>'''
if __name__ == '__main__':
    open('mark.svg','w').write(svg())
    open('mark-small.svg','w').write(svg(True))
    open('mark-medium.svg','w').write(svg(dot=False))
