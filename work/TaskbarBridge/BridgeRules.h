#pragma once
#include <windows.h>
#include <algorithm>
#include <cmath>
#include <vector>

namespace lumibar {
template<typename T> bool AddCandidate(std::vector<T>& values,T value) {
    if(std::find(values.begin(),values.end(),value)!=values.end()||values.size()>=16)return false;
    values.push_back(value);return true;
}
inline bool CompatibleWindowClass(WNDCLASSW const& found,WNDCLASSW const& expected) noexcept {
    return found.lpfnWndProc==expected.lpfnWndProc&&found.hInstance==expected.hInstance;
}
inline bool ContentOverlap(RECT window,RECT bar,UINT dpi,RECT& result) noexcept {
    // Capsule HWNDs include transparent shadow gutters. Never infer occlusion
    // from those gutters when only their shadow overlaps the taskbar.
    const LONG inset=std::min({(LONG)std::ceil(10.0*dpi/96.0),
        std::max(0L,(window.right-window.left-1)/2),std::max(0L,(window.bottom-window.top-1)/2)});
    window.left+=inset;window.right-=inset;window.top+=inset;window.bottom-=inset;
    return IntersectRect(&result,&window,&bar)!=FALSE;
}
}
