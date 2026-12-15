#!/usr/bin/env python3
"""Static source/resource checks; no C# compiler, transport or hardware required."""
from pathlib import Path
import json,re,xml.etree.ElementTree as ET
root=Path(__file__).resolve().parents[1]/'Vektor.Desktop'
meta=json.loads((root/'Metadata/VektorParameterMetadata.json').read_text())['parameters']
m={v['name']:v for v in meta}; assert len(m)==len(meta)
assert '2:Omni' in m['MAIN_PROP_TYPE']['values']
assert m['OMNI_CONF']['values']=='0:Unspecified,1:PLUS'
assert all(not n.endswith('_ANG') for n in m if n.startswith('OMNI'))
for pre in ('OMNI1','OMNI2','OMNIB','OMNIS'):
 for f in ('X','Y','F','SIGN'): assert pre+'_'+f in m
 for f in ('X','Y'): assert m[pre+'_'+f]['units']=='m'
for pre in ('OMNI1','OMNI2','THR_BOW','THR_STN'):
 for f in ('MID','MAX','SLEW','ENABLE'): assert pre+'_'+f in m
preset={}
for line in (root/'Commissioning/Ships/smart-dp-barge.param').read_text().splitlines():
 if not line.strip() or line.startswith('#'):continue
 k,v=line.split();assert k not in preset;assert k in m,k;preset[k]=float(v)
assert preset['MAIN_PROP_TYPE']==2 and preset['OMNI_CONF']==1
assert all(preset[p+'_ENABLE']==0 for p in ('OMNI1','OMNI2','THR_BOW','THR_STN'))
assert all(preset[p]==0 for p in ('VNAV_ENABLE','VNAV_HDG_ENABLE','VNAV_DP_ENABLE','VNAV_MODE','FAILSAFE'))
assert all(preset[p+'_F']==15 for p in ('OMNI1','OMNI2','OMNIB','OMNIS'))
expected=[(1,161),(2,162),(3,163),(161,1),(171,2),(121,3),(131,4),(4,201)]
assert [(int(preset[f'RT{i}_SRC']),int(preset[f'RT{i}_DST'])) for i in range(1,9)]==expected
assert all(preset[f'RT{i}_{f}']==0 for i in range(9,33) for f in ('SRC','DST'))
assert preset['VFN1_TYPE']==7
assert preset['VNAV_AL_MAX_SRG']==preset['VNAV_AL_MAX_SWAY']==preset['VNAV_AL_MAX_YAW']==30
assert abs(abs(preset['OMNI1_Y']-preset['OMNI2_Y'])*15+abs(preset['OMNIB_X']-preset['OMNIS_X'])*15-30)<1e-9
layouts=[json.loads(p.read_text()) for p in (root/'Commissioning/Vessels').glob('*.json')]
assert {d['id'] for d in layouts}=={'aft','vwt','ferry','azi-aft','omni-plus'}
layout=next(d for d in layouts if d['id']=='omni-plus');assert layout['propulsionFamily']==2 and layout['configuration']==1
assert len(layout['routes'])==len({r['destination'] for r in layout['routes']})==8
for p in root.rglob('*.axaml'): ET.parse(p)
for lang in ('en','de'):
 loc=json.loads((root/f'Localization/{lang}.json').read_text())
 for key in re.findall(r'\{DynamicResource (Omni\w+)\}', (root/'Views/OmniView.axaml').read_text()):assert key in loc,key
 assert 'PropulsionRunningOmni' in loc
code=(root/'Models/OmniRouteEndpoints.cs').read_text()
for code_id,name in [(161,'OMNI1.MOT_OUT'),(171,'OMNI2.MOT_OUT'),(161,'OMNI1.SURGE_IN'),(162,'OMNI1.SWAY_IN'),(163,'OMNI1.YAW_IN')]: assert str(code_id) in code and name in code
omni=(root/'Views/OmniView.axaml').read_text()
vsp=(root/'Views/VspView.axaml').read_text()
azi=(root/'Views/AzipodView.axaml').read_text()
# Keep OMNI inside the existing specialist-page design, not an independent dashboard.
for pattern in ('Classes="toolbar page-header"','Classes="page-title"','<views:SpecialistStatusHeader />','Classes="hardware-tab" Header="{DynamicResource VspSectionGeneral}"','<StackPanel Margin="12" Spacing="12">','Classes="panel" CornerRadius="5" Padding="14,12"'):
 assert all(pattern in view for view in (omni,vsp,azi)),pattern
for pattern in ('ColumnDefinitions="244,*"','Text="{DynamicResource VspInstallationPreview}"','Width="28" Height="26"','Content="⚙"','Height="208"'):
 assert pattern in omni and pattern in vsp,pattern
assert 'OmniGeometryCanvas' in omni
assert 'x:Name="PreviewResizeHandle"' in omni
assert omni.index('x:Name="LiveCanvas"') < omni.index('x:Name="PreviewResizeHandle"') < omni.index('x:Name="DriveCards"')
assert 'Height="208" MinHeight="208" MaxHeight="1000"' in omni
assert 'Cursor="SizeNorthSouth"' in omni
omni_view_code=(root/'Views/OmniView.axaml.cs').read_text()
for event in ('PointerPressed','PointerMoved','PointerReleased','PointerCaptureLost','KeyDown'):
 assert f'PreviewResize_{event}' in omni and f'PreviewResize_{event}(' in omni_view_code
assert 'LiveCanvas.Height=Math.Clamp(height,LiveCanvas.MinHeight,LiveCanvas.MaxHeight)' in omni_view_code
assert 'x:Name="EditorOverlay"' in omni
assert omni.index('x:Name="Fields"')>omni.index('x:Name="EditorOverlay"')
assert 'Moved?.Invoke' in (root/'Views/OmniGeometryCanvas.cs').read_text()
assert 'WritePropulsionParameterAsync' in (root/'ViewModels/MainWindowViewModel.Omni.cs').read_text()
print('PASS: OMNI metadata, preset and safe defaults, route IDs, commissioning catalog, all desktop XAML XML, localization resources and source wiring.')

# fix5: grouped Router nodes, shell overlay, centimetre editing and shared preview.
graph=(root/'ViewModels/Graph/RoutingGraphViewModels.cs').read_text()
router=(root/'ViewModels/RoutingViewModel.cs').read_text()
assert 'SetPropulsionNodes(PropulsionFamily? family)' in graph
assert 'AddOutput(main,"THRBOW.OUT"); AddOutput(main,"THRSTN.OUT");' in graph
assert 'DormantFamily(row)' in router and 'ConfirmedOmniOutputs' in router
assert 'three distinct RC axes required' in router and 'four unique local PWM outputs required' in router
assert 'OmniOverlayHost' in (root/'Views/MainView.axaml').read_text()
assert 'GeometryTable' in omni and 'X (cm)' in omni_view_code and 'Y (cm)' in omni_view_code
assert 'Grid {stepCm:0} cm · snap 1 cm' in (root/'Views/OmniGeometryCanvas.cs').read_text()
assert 'SaveOmniOfflineDraft' in omni_view_code and 'ValidateRawOmniWrite(name,value)' in (root/'ViewModels/MainWindowViewModel.cs').read_text()
assert 'OmniLivePreview' in (root/'Views/DashboardSurface.axaml').read_text() and 'OmniLivePreview' in (root/'Views/DpView.axaml').read_text()
for lang in ('en','de'):
 loc=json.loads((root/f'Localization/{lang}.json').read_text())
 for view in ('OmniView.axaml','DashboardSurface.axaml','NavigationStatusCard.axaml'):
  for key in re.findall(r'\{DynamicResource (Omni\w+)\}',(root/'Views'/view).read_text()): assert key in loc,key
print('PASS: grouped Router, shell overlay, centimetre editor, offline draft, raw write gate and shared preview source checks.')
