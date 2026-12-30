# Third-party notices

## Battery Hub — https://github.com/battery-hub/battery-hub (MIT)

Pil Göstergesi 3 was written with Battery Hub as its model. The time-left estimate, the handling of a
few device quirks (Delux mice on the charger, the MCHOSE status byte) and parts of the protocol
knowledge for PlayStation, Logitech, Razer and Xbox devices are adapted from it. No JavaScript source
file is included; the code here is a C# rewrite. Its licence:

```
MIT License

Copyright (c) 2026 Battery Hub contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Protocol references

Byte layouts were checked against the public documentation in these projects. Their code is not included.

- Linux kernel drivers `hid-playstation.c` and `hid-logitech-hidpp.c`
- Solaar (Logitech HID++)
- OpenRazer (Razer feature reports)
