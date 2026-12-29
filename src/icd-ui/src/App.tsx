import { useState } from 'react';
import type { Project } from './api/types';
import { Editor } from './components/Editor';
import { Projects } from './components/Projects';

export function App() {
  const [project, setProject] = useState<Project | null>(null);
  return project ? (
    <Editor key={project.directory} initial={project} onClose={() => setProject(null)} />
  ) : (
    <Projects onOpen={setProject} />
  );
}
