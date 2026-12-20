import {
  ActionButton,
  Button,
  ButtonGroup,
  Content,
  Dialog,
  DialogContainer,
  Footer,
  Heading,
  InlineAlert,
  ProgressCircle,
  Text,
  TextField,
} from '@react-spectrum/s2';
import ChevronRight from '@react-spectrum/s2/icons/ChevronRight';
import ChevronUp from '@react-spectrum/s2/icons/ChevronUp';
import Folder from '@react-spectrum/s2/icons/Folder';
import Home from '@react-spectrum/s2/icons/Home';
import Refresh from '@react-spectrum/s2/icons/Refresh';
import { style } from '@react-spectrum/s2/style' with { type: 'macro' };
import { useMutation, useQuery } from '@tanstack/react-query';
import { type FormEvent, useEffect, useState } from 'react';
import { useHostI18n } from '../i18n';
import {
  notifyAuthorizationFlowError,
  notifyAuthorizationFlowOutcome,
} from '../services/accessEval';
import { ApiError, formatHostError } from '../services/apiClient';
import { browseFilesystem, initiateAuthorizationFlow } from '../services/controlApi';
import { useShellStore } from '../state/shellStore';

const bodyStack = style({
  display: 'flex',
  flexDirection: 'column',
  gap: 12,
  minHeight: '[360px]',
});

const pathForm = style({
  display: 'flex',
  alignItems: 'end',
  gap: 8,
});

const navToolbar = style({
  display: 'flex',
  alignItems: 'center',
  gap: 8,
  flexWrap: 'wrap',
});

const breadcrumbBar = style({
  display: 'flex',
  alignItems: 'center',
  gap: 4,
  flexWrap: 'wrap',
  paddingX: 8,
  paddingY: 4,
  backgroundColor: 'layer-1',
  borderRadius: 'default',
  minHeight: 32,
});

const listBox = style({
  display: 'flex',
  flexDirection: 'column',
  borderWidth: 1,
  borderStyle: 'solid',
  borderColor: 'gray-200',
  borderRadius: 'lg',
  overflowY: 'auto',
  maxHeight: '[300px]',
  minHeight: '[220px]',
  backgroundColor: 'base',
});

const centerBox = style({
  display: 'flex',
  flexDirection: 'column',
  alignItems: 'center',
  justifyContent: 'center',
  gap: 8,
  padding: 32,
  flexGrow: 1,
});

const footerPath = style({
  font: 'code-xs',
  color: 'neutral-subdued',
  overflow: 'hidden',
  textOverflow: 'ellipsis',
  whiteSpace: 'nowrap',
  maxWidth: '[340px]',
});

function splitPathSegments(path: string): { label: string; target: string }[] {
  if (!path) {
    return [];
  }
  const isWindows = /^[A-Za-z]:[\\/]/.test(path);
  const sep = isWindows ? '\\' : '/';
  const normalized = path.replace(/[\\/]+$/, '');
  if (!normalized) {
    return [{ label: '/', target: '/' }];
  }
  if (isWindows) {
    const parts = normalized.split(/[\\/]+/).filter(Boolean);
    const result: { label: string; target: string }[] = [];
    parts.forEach((part, index) => {
      if (index === 0) {
        result.push({ label: `${part}\\`, target: `${part}\\` });
      } else {
        const prefix = result[index - 1].target.replace(/\\$/, '');
        result.push({ label: part, target: `${prefix}${sep}${part}` });
      }
    });
    return result;
  }
  const parts = normalized.split('/').filter(Boolean);
  const result: { label: string; target: string }[] = [{ label: '/', target: '/' }];
  let acc = '';
  for (const part of parts) {
    acc += `/${part}`;
    result.push({ label: part, target: acc });
  }
  return result;
}

function DirectoryBrowserContent({
  initialPath,
  onResolve,
}: {
  initialPath?: string;
  onResolve: (path: string | null) => void;
}) {
  const { locale, t } = useHostI18n();
  const [browsePath, setBrowsePath] = useState<string>(initialPath?.trim() ?? '');
  const [inputPath, setInputPath] = useState<string>(initialPath?.trim() ?? '');

  const fsQuery = useQuery({
    queryKey: ['host-fs', browsePath],
    queryFn: () => browseFilesystem(browsePath || undefined),
    retry: false,
  });

  const isForbidden = fsQuery.error instanceof ApiError && fsQuery.error.status === 403;
  const requestFsAccess = useMutation({
    mutationFn: () =>
      initiateAuthorizationFlow({
        resourceUri: 'lazytuihub://core/system/filesystem',
        mode: 'read',
        reason: t('directoryBrowser.requestAccessReason'),
      }),
    onSuccess: (flow) =>
      notifyAuthorizationFlowOutcome(flow, t, () => {
        void fsQuery.refetch();
      }),
    onError: (error) => notifyAuthorizationFlowError(error, t, locale),
  });

  useEffect(() => {
    if (fsQuery.data) {
      setInputPath(fsQuery.data.path ?? '');
    }
  }, [fsQuery.data]);

  const navigateTo = (nextPath: string) => {
    setBrowsePath(nextPath);
    setInputPath(nextPath);
  };

  const handlePathSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setBrowsePath(inputPath.trim());
  };

  const currentPath = fsQuery.data?.path ?? null;
  const parentPath = fsQuery.data?.parent ?? null;
  const homePath = fsQuery.data?.home ?? null;
  const segments = currentPath ? splitPathSegments(currentPath) : [];

  return (
    <Dialog size="L" data-react-aria-top-layer="true">
      <Heading slot="title">{t('directoryBrowser.title')}</Heading>
      <Content>
        <div className={bodyStack}>
          <form onSubmit={handlePathSubmit} className={pathForm}>
            <TextField
              label={t('directoryBrowser.pathLabel')}
              value={inputPath}
              onChange={setInputPath}
              placeholder={t('directoryBrowser.pathPlaceholder')}
              styles={style({ flexGrow: 1 })}
            />
            <Button type="submit" variant="secondary">
              {t('directoryBrowser.goButton')}
            </Button>
          </form>

          <div className={navToolbar}>
            <ActionButton isQuiet onPress={() => navigateTo('')} isDisabled={browsePath === ''}>
              <Text>{t('directoryBrowser.rootsButton')}</Text>
            </ActionButton>
            {homePath ? (
              <ActionButton isQuiet onPress={() => navigateTo(homePath)}>
                <Home />
                <Text>{t('directoryBrowser.homeButton')}</Text>
              </ActionButton>
            ) : null}
            <ActionButton
              isQuiet
              isDisabled={!currentPath}
              onPress={() => navigateTo(parentPath ?? '')}
            >
              <ChevronUp />
              <Text>{t('directoryBrowser.parentButton')}</Text>
            </ActionButton>
            <ActionButton
              isQuiet
              onPress={() => void fsQuery.refetch()}
              aria-label={t('directoryBrowser.refreshAria')}
            >
              <Refresh />
            </ActionButton>
          </div>

          {segments.length > 0 ? (
            <nav className={breadcrumbBar} aria-label={t('directoryBrowser.breadcrumbsAria')}>
              {segments.map((segment, index) => (
                <span key={segment.target} className="lth-breadcrumb-segment">
                  {index > 0 ? <ChevronRight /> : null}
                  <button
                    type="button"
                    className="lth-breadcrumb-btn"
                    onClick={() => navigateTo(segment.target)}
                  >
                    {segment.label}
                  </button>
                </span>
              ))}
            </nav>
          ) : null}

          {fsQuery.isError ? (
            <InlineAlert variant="negative">
              <Heading>{t('directoryBrowser.errorHeading')}</Heading>
              <Content>
                {formatHostError(fsQuery.error, t, t('directoryBrowser.errorFallback'), locale)}
              </Content>
            </InlineAlert>
          ) : null}

          {isForbidden ? (
            <div>
              <Button
                variant="accent"
                isDisabled={requestFsAccess.isPending}
                onPress={() => requestFsAccess.mutate()}
              >
                {t('authorization.requestAccessButton')}
              </Button>
            </div>
          ) : null}

          <div className={listBox} role="listbox" aria-label={t('directoryBrowser.listAria')}>
            {fsQuery.isLoading ? (
              <div className={centerBox}>
                <ProgressCircle aria-label={t('directoryBrowser.loadingAria')} isIndeterminate />
                <Text>{t('directoryBrowser.loadingText')}</Text>
              </div>
            ) : fsQuery.data && fsQuery.data.entries.length > 0 ? (
              fsQuery.data.entries.map((entry) => (
                <button
                  key={entry.path}
                  type="button"
                  className="lth-fs-row"
                  onClick={() => navigateTo(entry.path)}
                >
                  <span className="lth-fs-row-icon">
                    <Folder />
                  </span>
                  <span className="lth-fs-row-name">{entry.displayName}</span>
                  <span className="lth-fs-row-path">{entry.path}</span>
                </button>
              ))
            ) : !fsQuery.isError ? (
              <div className={centerBox}>
                <Text>{t('directoryBrowser.empty')}</Text>
              </div>
            ) : null}
          </div>
        </div>
      </Content>
      <Footer>
        <span className={footerPath} title={currentPath ?? t('directoryBrowser.footerEmptyTitle')}>
          {currentPath ?? t('directoryBrowser.footerEmptyText')}
        </span>
      </Footer>
      <ButtonGroup>
        <Button variant="secondary" onPress={() => onResolve(null)}>
          {t('common.cancel')}
        </Button>
        <Button variant="accent" isDisabled={!currentPath} onPress={() => onResolve(currentPath)}>
          {t('directoryBrowser.selectButton')}
        </Button>
      </ButtonGroup>
    </Dialog>
  );
}

export function DirectoryBrowserDialog() {
  const directoryPrompt = useShellStore((state) => state.directoryPrompt);
  const resolveDirectoryPrompt = useShellStore((state) => state.resolveDirectoryPrompt);

  return (
    <DialogContainer onDismiss={() => resolveDirectoryPrompt(null)}>
      {directoryPrompt ? (
        <DirectoryBrowserContent
          key={directoryPrompt.initialPath ?? '__roots__'}
          initialPath={directoryPrompt.initialPath}
          onResolve={resolveDirectoryPrompt}
        />
      ) : null}
    </DialogContainer>
  );
}
