# Contributing to SSSKL

Thanks for helping out. Read `CLAUDE.md` for how the code is organised, and run the tests of the parts you change.

## License of contributions

SSSKL is licensed under the GNU Affero General Public License v3.0 or later, with the additional permissions in
[LICENSE-EXCEPTIONS.md](LICENSE-EXCEPTIONS.md). By contributing, you agree that your contribution is licensed under
those same terms (inbound = outbound).

## Developer Certificate of Origin

Every commit must be signed off, to certify that you wrote it or otherwise have the right to submit it under the
project's license. Add the sign-off with `git commit -s`, which appends:

```
Signed-off-by: Your Name <your.email@example.com>
```

By signing off you agree to the Developer Certificate of Origin 1.1:

```
Developer Certificate of Origin
Version 1.1

Copyright (C) 2004, 2006 The Linux Foundation and its contributors.

Everyone is permitted to copy and distribute verbatim copies of this
license document, but changing it is not allowed.


Developer's Certificate of Origin 1.1

By making a contribution to this project, I certify that:

(a) The contribution was created in whole or in part by me and I
    have the right to submit it under the open source license
    indicated in the file; or

(b) The contribution is based upon previous work that, to the best
    of my knowledge, is covered under an appropriate open source
    license and I have the right under that license to submit that
    work with modifications, whether created in whole or in part
    by me, under the same open source license (unless I am
    permitted to submit under a different license), as indicated
    in the file; or

(c) The contribution was provided directly to me by some other
    person who certified (a), (b) or (c) and I have not modified
    it.

(d) I understand and agree that this project and the contribution
    are public and that a record of the contribution (including all
    personal information I submit with it, including my sign-off) is
    maintained indefinitely and may be redistributed consistent with
    this project or the open source license(s) involved.
```

## Dependencies

Only add dependencies under an open source license that can be combined with the AGPL (MIT, Apache-2.0, BSD, ISC,
MPL-2.0, LGPL, GPL-3.0 and the like). The license check on pull requests (`.github/workflows/license-check.yml`)
refuses others. After adding or updating one, regenerate [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) with
`python3 scripts/third-party-notices.py`.
