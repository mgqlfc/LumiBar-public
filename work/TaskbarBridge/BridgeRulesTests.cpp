#define NOMINMAX
#include "BridgeRules.h"
#include <cstdio>
static LRESULT CALLBACK One(HWND,UINT,WPARAM,LPARAM){return 0;}
static LRESULT CALLBACK Two(HWND,UINT,WPARAM,LPARAM){return 1;}
int main(){
    int failed=0,total=0;
    auto check=[&](bool ok,char const* name){++total;if(!ok)++failed;std::printf("%s %s\n",ok?"PASS":"FAIL",name);};
    std::vector<unsigned long long> handles;
    check(lumibar::AddCandidate(handles,7ULL)&&!lumibar::AddCandidate(handles,7ULL)&&handles.size()==1,"Repeated diagnostics callbacks do not create a false second root");
    for(unsigned long long i=8;i<40;i++)lumibar::AddCandidate(handles,i);
    check(handles.size()==16,"Candidate tracking remains bounded");
    WNDCLASSW expected{},found{};expected.lpfnWndProc=One;expected.hInstance=(HINSTANCE)1;found=expected;
    check(lumibar::CompatibleWindowClass(found,expected),"The same resident callback is compatible");
    found.lpfnWndProc=Two;
    check(!lumibar::CompatibleWindowClass(found,expected),"A stale class cannot dispatch a new object into an old callback");
    found=expected;found.hInstance=(HINSTANCE)2;
    check(!lumibar::CompatibleWindowClass(found,expected),"A callback from another native image is rejected");
    RECT overlap{};
    check(!lumibar::ContentOverlap({100,900,300,954},{0,948,1920,1000},96,overlap),"A shadow-only overlap cannot trigger layer repair");
    check(lumibar::ContentOverlap({100,900,300,954},{0,920,1920,1000},96,overlap)&&overlap.top==920&&overlap.bottom==944,"Actual capsule content overlap retains a valid layer probe");
    check(lumibar::ContentOverlap({-500,900,-450,950},{-1920,900,0,1080},192,overlap)&&overlap.right>overlap.left,"High DPI negative-monitor coordinates keep a nonempty content probe");
    check(lumibar::ContentOverlap({0,0,4,4},{0,0,20,20},192,overlap)&&overlap.right>overlap.left,"Tiny external renderer windows never produce inverted content bounds");
    std::printf("%d/%d passed\n",total-failed,total);return failed?1:0;
}
