import { CheckCircle2, Upload as UploadIcon, XCircle } from "lucide-react";
import type React from "react";
import { useRef, useState } from "react";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { useUploadFiles } from "@/hooks/useFiles";

const maxFileSize = 30 * 1024 * 1024;
const maxFiles = 10;
const allowedExtensions = [".mp3", ".m4a", ".ogg", ".oga", ".opus", ".wav", ".flac"];

const isAllowed = (file: File) =>
  file.size > 0 &&
  file.size <= maxFileSize &&
  allowedExtensions.some((extension) => file.name.toLowerCase().endsWith(extension));

export const UploadPage = () => {
  const fileInputRef = useRef<HTMLInputElement>(null);
  const uploadMutation = useUploadFiles();
  const [selectedFiles, setSelectedFiles] = useState<File[]>([]);
  const [successfulUploads, setSuccessfulUploads] = useState<string[]>([]);
  const [failedUploads, setFailedUploads] = useState<string[]>([]);

  const handleFileSelect = (event: React.ChangeEvent<HTMLInputElement>) => {
    setSelectedFiles(Array.from(event.target.files ?? []));
    setSuccessfulUploads([]);
    setFailedUploads([]);
  };

  const validFiles = selectedFiles.filter(isAllowed);
  const invalidFiles = selectedFiles.filter((file) => !isAllowed(file));
  const tooManyFiles = validFiles.length > maxFiles;

  const handleUpload = () => {
    uploadMutation.mutate(validFiles, {
      onSuccess: (result) => {
        setSuccessfulUploads([...new Set(result.successful ?? [])]);
        setFailedUploads([...new Set([...(result.failed ?? []), ...invalidFiles.map((file) => file.name)])]);
        setSelectedFiles([]);

        if (fileInputRef.current) {
          fileInputRef.current.value = "";
        }
      },
    });
  };

  return (
    <div className="flex items-center justify-center min-h-screen p-4">
      <Card className="w-full max-w-md">
        <CardHeader>
          <CardTitle className="flex items-center gap-2">
            <UploadIcon className="size-5" />
            Upload songs
          </CardTitle>
          <CardDescription>
            Audio files ({allowedExtensions.join(", ")}) up to 30 MB, at most {maxFiles} at once
          </CardDescription>
        </CardHeader>
        <CardContent className="space-y-4">
          <Input
            ref={fileInputRef}
            type="file"
            multiple
            accept={allowedExtensions.join(",")}
            onChange={handleFileSelect}
            disabled={uploadMutation.isPending}
            className="cursor-pointer"
            data-testid="upload-input"
          />

          {invalidFiles.length > 0 && (
            <p className="text-sm text-destructive">
              Skipped (not an allowed audio file or too large): {invalidFiles.map((file) => file.name).join(", ")}
            </p>
          )}

          {tooManyFiles && <p className="text-sm text-destructive">Select at most {maxFiles} files.</p>}

          <Button
            onClick={handleUpload}
            disabled={uploadMutation.isPending || validFiles.length === 0 || tooManyFiles}
            className="w-full"
          >
            {uploadMutation.isPending ? "Uploading..." : `Upload ${validFiles.length || ""}`.trim()}
          </Button>

          {successfulUploads.length > 0 && (
            <div className="space-y-2" data-testid="upload-successful">
              <div className="flex items-center gap-2 text-sm font-semibold text-green-600 dark:text-green-400">
                <CheckCircle2 className="size-4" />
                Successful
              </div>
              <ul className="space-y-1 text-sm">
                {successfulUploads.map((filename) => (
                  <li key={filename} className="text-green-600 dark:text-green-400">
                    {filename}
                  </li>
                ))}
              </ul>
            </div>
          )}

          {failedUploads.length > 0 && (
            <div className="space-y-2" data-testid="upload-failed">
              <div className="flex items-center gap-2 text-sm font-semibold text-red-600 dark:text-red-400">
                <XCircle className="size-4" />
                Failed
              </div>
              <ul className="space-y-1 text-sm">
                {failedUploads.map((filename) => (
                  <li key={filename} className="text-red-600 dark:text-red-400">
                    {filename}
                  </li>
                ))}
              </ul>
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  );
};
