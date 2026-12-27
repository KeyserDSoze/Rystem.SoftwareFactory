import unittest
import bpy
from scene import create_scene


class SceneTests(unittest.TestCase):
    def test_create_scene(self):
        scene = create_scene("FactoryTest")
        try:
            self.assertTrue(scene.name.startswith("FactoryTest"))
        finally:
            bpy.data.scenes.remove(scene)
