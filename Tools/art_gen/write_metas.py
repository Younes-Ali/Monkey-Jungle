"""Write Unity .meta files for Assets/Art/Environment PNGs (stable guids)."""
import os, hashlib, glob

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
DIR = os.path.join(ROOT, 'Assets', 'Art', 'Environment')

CFG = {
    'bg_sky_jungle.png': dict(ppu=100, pivot=(0.5, 0.5), compression=0),
    'bg_jungle_mid.png': dict(ppu=100, pivot=(0.5, 0.5)),
    'ground_tile.png': dict(ppu=128, pivot=(0.5, 0.5)),
    'cliff_tile.png': dict(ppu=512, pivot=(0.5, 0.5)),
    'water_tile.png': dict(ppu=128, pivot=(0.5, 0.5)),
    'grass_fringe.png': dict(ppu=192, pivot=(0.5, 0.0)),
    'tree_broad_1.png': dict(ppu=100, pivot=(0.5, 0.0)),
    'tree_broad_2.png': dict(ppu=100, pivot=(0.5, 0.0)),
    'tree_broad_3.png': dict(ppu=100, pivot=(0.5, 0.0)),
    'tree_palm_1.png': dict(ppu=100, pivot=(0.5, 0.0)),
    'tree_palm_2.png': dict(ppu=100, pivot=(0.5, 0.0)),
    'bush_1.png': dict(ppu=128, pivot=(0.5, 0.0)),
    'bush_2.png': dict(ppu=128, pivot=(0.5, 0.0)),
    'fern_1.png': dict(ppu=128, pivot=(0.5, 0.0)),
}

TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 12
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 4
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 0
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 9
  spritePivot: {{x: {px}, y: {py}}}
  spritePixelsToUnits: {ppu}
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: {compression}
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: {sprite_id}
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

def guid_for(name):
    return hashlib.md5(('monkeyjungle.env.' + name).encode()).hexdigest()

if __name__ == '__main__':
    for png in sorted(glob.glob(os.path.join(DIR, '*.png'))):
        name = os.path.basename(png)
        cfg = CFG.get(name, dict(ppu=128, pivot=(0.5, 0.5)))
        g = guid_for(name)
        sid = hashlib.md5(('monkeyjungle.sprite.' + name).encode()).hexdigest()
        txt = TEMPLATE.format(guid=g, px=cfg['pivot'][0], py=cfg['pivot'][1], ppu=cfg['ppu'],
                              compression=cfg.get('compression', 1), sprite_id=sid)
        with open(png + '.meta', 'w', encoding='utf-8', newline='\n') as f:
            f.write(txt)
        print('meta', name, g, cfg)
