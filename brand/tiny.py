def tiny(n):
    # n = 16 or 20 or 24: hand-placed on the pixel grid
    if n == 16:
        hook = 'M6.6 4.9 A1.9 1.9 0 1 1 8.75 6.6 L8 7.3 V8'
        body = 'M8 8 L2.9 11.6 H13.1 Z'; sw = 1.45; rx = 3.6
    elif n == 20:
        hook = 'M8.2 5.6 A2.3 2.3 0 1 1 10.9 7.9 L10 8.6 V9.8'
        body = 'M10 9.8 L3.8 14.4 H16.2 Z'; sw = 1.7; rx = 4.5
    else:
        hook = 'M9.9 6.6 A2.7 2.7 0 1 1 13.1 9.4 L12 10.2 V11.6'
        body = 'M12 11.6 L4.6 17.1 H19.4 Z'; sw = 2.0; rx = 5.4
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="{n}" height="{n}" viewBox="0 0 {n} {n}">
<defs><linearGradient id="bg" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#06B6D4"/><stop offset=".55" stop-color="#0E7490"/><stop offset="1" stop-color="#059669"/></linearGradient></defs>
<rect x="0" y="0" width="{n}" height="{n}" rx="{rx}" fill="url(#bg)"/>
<path d="{hook} {body}" fill="none" stroke="#fff" stroke-width="{sw}" stroke-linecap="round" stroke-linejoin="round"/></svg>'''
for n in (16,20,24): open(f'tiny{n}.svg','w').write(tiny(n))
